using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Accounts;

// A refusal whose message is safe to print as it is: it names the environment
// variable or the rule that was not met, never a value.
public sealed class JurySeedException(string message) : Exception(message);

public sealed record JuryAccountOutcome(string Mode, string Username, bool Created);

public sealed record JurySeedSummary(IReadOnlyList<JuryAccountOutcome> Accounts)
{
    public int Created => Accounts.Count(account => account.Created);

    public int Updated => Accounts.Count(account => !account.Created);
}

// One account per mode for the competition's test accounts. Idempotent: a second
// run finds the same three usernames and resets their passwords and modes rather
// than making three more. Reads the six values from configuration, which in
// practice means six environment variables -- nothing is defaulted, nothing is
// compiled in, and no value is ever written to the log or to standard output.
public sealed class JuryAccountSeeder(
    WardlineDbContext database,
    IPasswordHashing hashing,
    IOptions<AccountOptions> options,
    TimeProvider clock)
{
    // The environment variable names, documented in .env.production.example.
    // Read straight off configuration: the default host builder adds every
    // environment variable as a configuration key under its own name, so these
    // need no section and no compose change to be passed through.
    public const string UsernameVariablePattern = "WARDLINE_JURY_{0}_USERNAME";

    public const string PasswordVariablePattern = "WARDLINE_JURY_{0}_PASSWORD";

    // problem -> PROBLEM, and so on: the modes the API already knows, so adding
    // a mode cannot leave this list behind.
    public static IReadOnlyList<string> Modes { get; } = UserModes.All;

    public static string UsernameVariable(string mode) =>
        string.Format(null, UsernameVariablePattern, mode.ToUpperInvariant());

    public static string PasswordVariable(string mode) =>
        string.Format(null, PasswordVariablePattern, mode.ToUpperInvariant());

    public static IReadOnlyList<string> AllVariables { get; } =
        [.. Modes.SelectMany(mode => new[] { UsernameVariable(mode), PasswordVariable(mode) })];

    private readonly AccountOptions _options = options.Value;

    public async Task<JurySeedSummary> SeedAsync(
        IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        // The schema first. This command runs before the web host, so it never
        // applies migrations itself (that is the API's job at startup, see
        // MigrationExtensions); without this check a fresh database would fail
        // with a relation-does-not-exist error instead of saying what to do.
        var pending = await database.Database.GetPendingMigrationsAsync(cancellationToken);

        if (pending.Any())
        {
            throw new JurySeedException(
                "the database schema is behind. Start the backend once so that migrations are "
                + "applied, then run this again.");
        }

        // Everything is read and checked before anything is written, so a typo
        // in the third password cannot leave one and a half accounts behind.
        var requested = Read(configuration);

        var outcomes = new List<JuryAccountOutcome>(requested.Count);

        foreach (var account in requested)
        {
            outcomes.Add(await ApplyAsync(account, cancellationToken));
        }

        await database.SaveChangesAsync(cancellationToken);

        return new JurySeedSummary(outcomes);
    }

    private List<Requested> Read(IConfiguration configuration)
    {
        var requested = new List<Requested>(Modes.Count);

        foreach (var mode in Modes)
        {
            var usernameVariable = UsernameVariable(mode);
            var passwordVariable = PasswordVariable(mode);

            var username = configuration[usernameVariable];
            var password = configuration[passwordVariable];

            if (string.IsNullOrWhiteSpace(username))
            {
                throw new JurySeedException($"{usernameVariable} is not set.");
            }

            if (string.IsNullOrEmpty(password))
            {
                throw new JurySeedException($"{passwordVariable} is not set.");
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
                throw new JurySeedException($"{usernameVariable} is not a usable username ({usernameProblem})");
            }

            if (!PasswordPolicy.IsAcceptable(
                    password, _options.MinPasswordLength, _options.MaxPasswordLength, out var passwordProblem))
            {
                throw new JurySeedException($"{passwordVariable} does not meet the password policy ({passwordProblem})");
            }

            requested.Add(new Requested(UserModes.Parse(mode), display, normalized, password));
        }

        var duplicates = requested
            .GroupBy(account => account.Normalized, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            throw new JurySeedException(
                "the three usernames must differ; these normalize to the same value: "
                + string.Join(", ", duplicates));
        }

        return requested;
    }

    private async Task<JuryAccountOutcome> ApplyAsync(Requested account, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        var existing = await database.Users.SingleOrDefaultAsync(
            user => user.NormalizedUsername == account.Normalized, cancellationToken);

        if (existing is null)
        {
            database.Users.Add(new User
            {
                Mode = account.Mode,
                Username = account.Display,
                NormalizedUsername = account.Normalized,
                PasswordHash = hashing.Hash(account.Password),
                CreatedAt = now,
                UpdatedAt = now,
            });

            return new JuryAccountOutcome(UserModes.ToWire(account.Mode), account.Display, Created: true);
        }

        // A re-run is how a password is changed and how an account that was
        // soft-deleted or left in the wrong mode is put back in order. The GUID
        // and everything hanging off it are untouched, so a jury account keeps
        // whatever was demonstrated with it.
        existing.Mode = account.Mode;
        existing.Username = account.Display;
        existing.PasswordHash = hashing.Hash(account.Password);
        existing.IsActive = true;
        existing.DeletedAt = null;
        existing.UpdatedAt = now;

        return new JuryAccountOutcome(UserModes.ToWire(account.Mode), account.Display, Created: false);
    }

    private sealed record Requested(UserMode Mode, string Display, string Normalized, string Password);
}
