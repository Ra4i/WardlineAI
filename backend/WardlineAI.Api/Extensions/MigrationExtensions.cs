using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Extensions;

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
                await using var scope = app.Services.CreateAsyncScope();

                await scope.ServiceProvider
                    .GetRequiredService<WardlineDbContext>()
                    .Database
                    .MigrateAsync(cancellationToken);

                logger.LogInformation("Database migrations are up to date.");

                // Runtime-seeded content follows the schema it needs.
                var seeded = await scope.ServiceProvider
                    .GetRequiredService<SubstanceContentSeeder>()
                    .SeedAsync(cancellationToken);

                logger.LogInformation(
                    "Drug A–Z is up to date ({Added} added, {Updated} updated, {Removed} removed).",
                    seeded.Added,
                    seeded.Updated,
                    seeded.Removed);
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

    private static bool IsStillStarting(Exception exception) => exception switch
    {
        DbException database => database.IsTransient,
        SocketException => true,
        TimeoutException => true,
        _ => exception.InnerException is not null && IsStillStarting(exception.InnerException),
    };
}
