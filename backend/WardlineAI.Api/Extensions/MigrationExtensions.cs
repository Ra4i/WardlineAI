using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Extensions;

// Applies pending migrations at startup, so a fresh `docker compose up` serves
// its first request against a real schema instead of failing with
// relation "users" does not exist.
//
// Compose already waits for Postgres's healthcheck before starting the API, but
// a healthcheck says the server answers — not that it is accepting connections
// on the application's database yet — so the first attempt is still allowed to
// fail. Hence the retry.
public static class MigrationExtensions
{
    private const int MaxAttempts = 10;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    public static async Task MigrateWardlineDatabaseAsync(
        this WebApplication app, CancellationToken cancellationToken = default)
    {
        var logger = app.Services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(MigrationExtensions).FullName!);

        if (!app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.AutoMigrate)
        {
            logger.LogInformation("Database:AutoMigrate is off; leaving the schema alone.");
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // A scope of its own: DbContext is registered scoped, and the
                // root provider has no scope of its own to lend it.
                await using var scope = app.Services.CreateAsyncScope();

                await scope.ServiceProvider
                    .GetRequiredService<WardlineDbContext>()
                    .Database
                    .MigrateAsync(cancellationToken);

                logger.LogInformation("Database migrations are up to date.");
                return;
            }
            catch (Exception exception) when (attempt < MaxAttempts && IsStillStarting(exception))
            {
                logger.LogWarning(
                    "The database is not accepting connections yet (attempt {Attempt} of {MaxAttempts}); retrying in {Seconds}s.",
                    attempt,
                    MaxAttempts,
                    RetryDelay.TotalSeconds);

                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    // Only a database that has not finished starting is worth waiting for. A
    // migration that fails on its own SQL fails identically ten times over, and
    // burying that under twenty seconds of retries turns a clear error into a
    // slow one.
    private static bool IsStillStarting(Exception exception) => exception switch
    {
        DbException database => database.IsTransient,
        SocketException => true,
        TimeoutException => true,
        _ => exception.InnerException is not null && IsStillStarting(exception.InnerException),
    };
}
