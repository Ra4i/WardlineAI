using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Services.Accounts;

// A refusal whose message is safe to print as it is: it names the environment
// variable or the rule that was not met, never a value.
public sealed class AdminSeedException(string message) : Exception(message);

public sealed record AdminSeedOutcome(string Username, bool Created, bool Promoted);

// The only way an admin exists. Reads the two values from configuration, which
// in practice means two environment variables -- nothing is defaulted, nothing
// is compiled in, and no value is ever written to the log or to standard
// output.
//
// Idempotent: a second run finds the same username and resets its password and
// role rather than making another account. The GUID is untouched, so an admin
// keeps whatever was authored with it.
//
// Nothing reachable over HTTP calls this. POST /account/claim creates ordinary
// users and has no role parameter to ignore, which is why there is no test for
// "claim refuses to set a role" beyond proving the field is not bound.
public sealed class AdminAccountSeeder(
    WardlineDbContext database,
    IPasswordHashing hashing,
    IOptions<AccountOptions> options,
    TimeProvider clock)
{
    // The environment variable names, documented in .env.production.example.
    // Read straight off configuration: the default host builder adds every
    // environment variable as a configuration key under its own name, so these
    // need no section and no compose change to be passed through.
    public const string UsernameVariable = "WARDLINE_ADMIN_USERNAME";

    public const string PasswordVariable = "WARDLINE_ADMIN_PASSWORD";

    public static IReadOnlyList<string> AllVariables { get; } = [UsernameVariable, PasswordVariable];

    private readonly AccountOptions _options = options.Value;

    public async Task<AdminSeedOutcome> SeedAsync(
        IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        // The schema first. This command runs before the web host, so it never
        // applies migrations itself (that is the API's job at startup, see
        // MigrationExtensions); without this check a database that predates the
        // role column would fail with a column-does-not-exist error instead of
        // saying what to do.
        var pending = await database.Database.GetPendingMigrationsAsync(cancellationToken);

        if (pending.Any())
        {
            throw new AdminSeedException(
                "the database schema is behind. Start the backend once so that migrations are "
                + "applied, then run this again.");
        }

        var requested = Read(configuration);

        var now = clock.GetUtcNow();

        var existing = await database.Users.SingleOrDefaultAsync(
            user => user.NormalizedUsername == requested.Normalized, cancellationToken);

        AdminSeedOutcome outcome;

        if (existing is null)
        {
            database.Users.Add(new User
            {
                Username = requested.Display,
                NormalizedUsername = requested.Normalized,
                PasswordHash = hashing.Hash(requested.Password),
                Role = UserRole.Admin,
                CreatedAt = now,
                UpdatedAt = now,
            });

            outcome = new AdminSeedOutcome(requested.Display, Created: true, Promoted: false);
        }
        else
        {
            // A re-run is how the admin password is changed, and how an account
            // left inactive is put back in order. It is also the only way an
            // existing account becomes an admin -- deliberately an operator
            // action on the server, not something the API can do.
            var promoted = existing.Role != UserRole.Admin;

            existing.Username = requested.Display;
            existing.PasswordHash = hashing.Hash(requested.Password);
            existing.Role = UserRole.Admin;
            existing.IsActive = true;
            existing.DeletedAt = null;
            existing.UpdatedAt = now;

            outcome = new AdminSeedOutcome(requested.Display, Created: false, Promoted: promoted);
        }

        await database.SaveChangesAsync(cancellationToken);

        return outcome;
    }

    private Requested Read(IConfiguration configuration)
    {
        var username = configuration[UsernameVariable];
        var password = configuration[PasswordVariable];

        if (string.IsNullOrWhiteSpace(username))
        {
            throw new AdminSeedException($"{UsernameVariable} is not set.");
        }

        if (string.IsNullOrEmpty(password))
        {
            throw new AdminSeedException($"{PasswordVariable} is not set.");
        }

        if (!UsernamePolicy.TryNormalize(
                username,
                _options.MinUsernameLength,
                _options.MaxUsernameLength,
                out var display,
                out var normalized,
                out var usernameProblem))
        {
            // The rule, not the value.
            throw new AdminSeedException($"{UsernameVariable} is not a usable username ({usernameProblem})");
        }

        if (!PasswordPolicy.IsAcceptable(
                password, _options.MinPasswordLength, _options.MaxPasswordLength, out var passwordProblem))
        {
            throw new AdminSeedException(
                $"{PasswordVariable} does not meet the password policy ({passwordProblem})");
        }

        return new Requested(display, normalized, password);
    }

    private sealed record Requested(string Display, string Normalized, string Password);
}
