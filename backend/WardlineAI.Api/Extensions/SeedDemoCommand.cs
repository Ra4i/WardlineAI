using WardlineAI.Api.Services.Demo;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Extensions;

// `dotnet run --project backend/WardlineAI.Api -- seed-demo [--reset] [--user-id <guid>]`
// fills one existing user with fictional demo data and exits; the web host never
// starts and no route exists for it. It refuses unless Demo:SeedEnabled is true
// (env: Demo__SeedEnabled=true), so it cannot run by accident in production.
// Output names counts and ids only, never a token, key or connection string.
public static class SeedDemoCommand
{
    public const string Name = "seed-demo";

    public const string EnabledSetting = "Demo:SeedEnabled";

    private const string Usage = "Usage: seed-demo [--reset] [--user-id <guid>]";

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

        if (!TryParse(args[1..], out var reset, out var userId, out var problem))
        {
            await output.WriteLineAsync($"{problem} {Usage}");

            return 2;
        }

        // Anything that is not a clean "true" refuses (GetValue<bool> would throw on junk).
        if (!bool.TryParse(configuration[EnabledSetting], out var enabled) || !enabled)
        {
            await output.WriteLineAsync(
                $"Refusing to seed: {EnabledSetting} is not true. Set it for this one run "
                + "(environment variable Demo__SeedEnabled=true) and unset it afterwards.");

            return 1;
        }

        await using var scope = services.CreateAsyncScope();

        DemoSeedSummary summary;

        try
        {
            summary = await scope.ServiceProvider
                .GetRequiredService<DemoDataSeeder>()
                .SeedAsync(userId, reset, cancellationToken);
        }
        catch (DemoSeedException refusal)
        {
            await output.WriteLineAsync($"Not seeded: {refusal.Message}");

            return 1;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Only the type: a database error can carry connection details.
            await output.WriteLineAsync(
                $"Seeding failed ({exception.GetType().Name}); nothing was changed. "
                + "Is the database reachable and migrated (start the app once)? "
                + "Is Encryption:Key set to the same key the API uses?");

            return 1;
        }

        var forecast = await TryForecastAsync(scope.ServiceProvider, summary.UserId, cancellationToken);

        await WriteSummaryAsync(output, summary, forecast);

        return 0;
    }

    // Needs the AI service, so it is optional: any failure is a skip, not an error.
    private static async Task<string> TryForecastAsync(
        IServiceProvider services, Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            if (!await services.GetRequiredService<AiServiceClient>().IsHealthyAsync(cancellationToken))
            {
                return "skipped (the AI service answered but is not healthy)";
            }

            return await services.GetRequiredService<RiskPredictionService>()
                .RefreshAsync(userId, force: true, cancellationToken)
                ? "stored"
                : "skipped (the AI service gave no usable forecast)";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return $"skipped (the AI service is not reachable: {exception.GetType().Name})";
        }
    }

    private static async Task WriteSummaryAsync(TextWriter output, DemoSeedSummary summary, string forecast)
    {
        await output.WriteLineAsync($"Seeded demo data for user {summary.UserId} (mode: problem).");

        if (summary.RemovedRows > 0)
        {
            await output.WriteLineAsync($"  removed before re-creating: {summary.RemovedRows} rows");
        }

        await output.WriteLineAsync($"  risk assessment:  1 ({summary.RiskLevel}, score {summary.RiskScore})");
        await output.WriteLineAsync(
            $"  action plan:      1 ({summary.Tasks} tasks, {summary.TasksCompleted} completed)");
        await output.WriteLineAsync(
            $"  diary entries:    {summary.DiaryEntries} ({summary.FirstDiaryDate:yyyy-MM-dd} to {summary.LastDiaryDate:yyyy-MM-dd})");
        await output.WriteLineAsync($"  progress snapshots: {summary.ProgressSnapshots}");
        await output.WriteLineAsync($"  diary insights:   {summary.Insights}");
        await output.WriteLineAsync($"  points:           {summary.Points} (level {summary.Level}), badges: {summary.Badges}");
        await output.WriteLineAsync($"  risk forecast:    {forecast}");
        await output.WriteLineAsync("Pull to refresh in the app.");
    }

    private static bool TryParse(string[] options, out bool reset, out Guid? userId, out string problem)
    {
        reset = false;
        userId = null;
        problem = string.Empty;

        for (var i = 0; i < options.Length; i++)
        {
            var option = options[i];

            if (option == "--reset")
            {
                reset = true;
                continue;
            }

            string? value = null;

            if (option == "--user-id" && i + 1 < options.Length)
            {
                value = options[++i];
            }
            else if (option.StartsWith("--user-id=", StringComparison.Ordinal))
            {
                value = option["--user-id=".Length..];
            }

            if (value is null)
            {
                problem = $"Unrecognised argument '{option}'.";

                return false;
            }

            if (!Guid.TryParse(value, out var parsed))
            {
                problem = "--user-id needs a GUID.";

                return false;
            }

            userId = parsed;
        }

        return true;
    }
}
