using WardlineAI.Api.Services.Accounts;

namespace WardlineAI.Api.Extensions;

// `dotnet run --project backend/WardlineAI.Api -- seed-admin` creates (or
// resets) the one administrator account and exits; the web host never starts
// and no route exists for it.
//
// A command of its own rather than part of seed-jury: the two have different
// variables and different lifetimes, and making an admin should not require
// setting the six jury values as well.
//
// The two values come from environment variables and nothing else -- no
// defaults, no arguments, no values in any committed file. See
// .env.production.example for the names.
//
// Output names the username. It never prints a password, and neither does any
// refusal: a refusal names the variable or the rule.
public static class SeedAdminCommand
{
    public const string Name = "seed-admin";

    private const string Usage = "Usage: seed-admin";

    // Null when the arguments are not this command, so the app starts normally.
    public static async Task<int?> RunIfRequestedAsync(
        string[] args,
        IServiceProvider services,
        IConfiguration configuration,
        TextWriter output,
        CancellationToken cancellationToken = default)
    {
        if (args is not [Name, ..])
        {
            return null;
        }

        if (args.Length > 1)
        {
            await output.WriteLineAsync($"Unrecognised argument '{args[1]}'. {Usage}");

            return 2;
        }

        // Named before anything is attempted, so an operator who has set
        // neither learns both names at once rather than one per run.
        var missing = AdminAccountSeeder.AllVariables
            .Where(variable => string.IsNullOrWhiteSpace(configuration[variable]))
            .ToList();

        if (missing.Count > 0)
        {
            await output.WriteLineAsync(
                "Refusing to seed: these environment variables are not set: "
                + string.Join(", ", missing)
                + ". Set both for this one run; nothing is defaulted and no value is read from a "
                + "committed file.");

            return 1;
        }

        await using var scope = services.CreateAsyncScope();

        AdminSeedOutcome outcome;

        try
        {
            outcome = await scope.ServiceProvider
                .GetRequiredService<AdminAccountSeeder>()
                .SeedAsync(configuration, cancellationToken);
        }
        catch (AdminSeedException refusal)
        {
            await output.WriteLineAsync($"Not seeded: {refusal.Message}");

            return 1;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Only the type: a database error can carry connection details.
            await output.WriteLineAsync(
                $"Seeding failed ({exception.GetType().Name}); nothing was changed. "
                + "Is the database reachable and migrated (start the backend once)?");

            return 1;
        }

        var what = outcome.Created
            ? "created"
            : outcome.Promoted
                ? "promoted to admin, password reset"
                : "password reset";

        await output.WriteLineAsync($"Administrator is in place: {outcome.Username} ({what}).");

        await output.WriteLineAsync(
            "The password was not printed. There is no password reset: if it is lost, run this "
            + "command again with a new value.");

        return 0;
    }
}
