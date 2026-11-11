using WardlineAI.Api.Services.Accounts;

namespace WardlineAI.Api.Extensions;

// `dotnet run --project backend/WardlineAI.Api -- seed-jury` creates (or resets)
// the three competition test accounts, one per mode, and exits; the web host
// never starts and no route exists for it.
//
// The six values come from environment variables and nothing else -- no
// defaults, no arguments, no values in any committed file. See
// .env.production.example for the names and for the command that runs this
// against the production overlay.
//
// Output names the modes and the usernames. It never prints a password, and
// neither does any refusal: a refusal names the variable or the rule.
public static class SeedJuryCommand
{
    public const string Name = "seed-jury";

    private const string Usage = "Usage: seed-jury";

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

        // Named before anything is attempted, so an operator who has set none of
        // them learns all six names at once rather than one per run.
        var missing = JuryAccountSeeder.AllVariables
            .Where(variable => string.IsNullOrWhiteSpace(configuration[variable]))
            .ToList();

        if (missing.Count > 0)
        {
            await output.WriteLineAsync(
                "Refusing to seed: these environment variables are not set: "
                + string.Join(", ", missing)
                + ". Set all six for this one run; nothing is defaulted and no value is read from a committed file.");

            return 1;
        }

        await using var scope = services.CreateAsyncScope();

        JurySeedSummary summary;

        try
        {
            summary = await scope.ServiceProvider
                .GetRequiredService<JuryAccountSeeder>()
                .SeedAsync(configuration, cancellationToken);
        }
        catch (JurySeedException refusal)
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

        await WriteSummaryAsync(output, summary);

        return 0;
    }

    private static async Task WriteSummaryAsync(TextWriter output, JurySeedSummary summary)
    {
        await output.WriteLineAsync(
            $"Jury accounts are in place ({summary.Created} created, {summary.Updated} updated).");

        foreach (var account in summary.Accounts)
        {
            var what = account.Created ? "created" : "password and mode reset";

            await output.WriteLineAsync($"  {account.Mode,-8} {account.Username} ({what})");
        }

        await output.WriteLineAsync(
            "Passwords were not printed. There is no password reset: if one is lost, run this "
            + "command again with a new value for that account.");
    }
}
