using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WardlineAI.Api.Data;
using WardlineAI.Api.Extensions;
using WardlineAI.Api.Services.ActionPlan;
using WardlineAI.Api.Services.Diary;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class DemoSeedTests(PostgresFixture fixture)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Seeding_a_fresh_user_creates_the_expected_data()
    {
        using var factory = CreateFactory();
        var (userId, token) = await CreateUserAsync(factory);

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(0, exitCode);
        Assert.DoesNotContain(token, output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();

        var user = await context.Users.SingleAsync(row => row.Id == userId);
        Assert.Equal(UserMode.Problem, user.Mode);

        var assessment = await context.RiskAssessments.SingleAsync(row => row.UserId == userId);
        Assert.Equal(RiskLevels.Moderate, assessment.RiskLevel);
        Assert.NotNull(assessment.Score);

        var plan = await context.ActionPlans.Include(row => row.Tasks).SingleAsync(row => row.UserId == userId);
        Assert.Equal(ActionPlanStatuses.Active, plan.Status);
        Assert.Equal(assessment.Id, plan.RiskAssessmentId);
        Assert.Equal(PlanGeneratorService.TasksPerLevel[RiskLevels.Moderate], plan.Tasks.Count);
        Assert.Equal(4, plan.Tasks.Count(task => task.IsCompleted));
        Assert.All(plan.Tasks.Where(task => task.IsCompleted), task => Assert.NotNull(task.CompletedAt));
        Assert.Equal(Today, plan.Tasks.Max(task => task.DueDate));

        var entries = await context.JournalEntries
            .Where(row => row.UserId == userId)
            .OrderBy(row => row.EntryDate)
            .ToListAsync();
        Assert.Equal(21, entries.Count);
        Assert.Equal(Today.AddDays(-20), entries[0].EntryDate);
        Assert.Equal(Today, entries[^1].EntryDate);
        Assert.All(entries, entry => Assert.True(entry.CreatedAt <= DateTimeOffset.UtcNow));

        var snapshots = await context.ProgressSnapshots.CountAsync(row => row.UserId == userId);
        Assert.Equal(21, snapshots);

        var insights = await context.DiaryInsights.SingleAsync(row => row.UserId == userId);
        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        var cravingDay = Assert.Single(
            insights.Insights.Insights, insight => insight.Kind == DiaryInsightsAnalyzer.KindCravingDay);
        Assert.Contains("петък", cravingDay.Statement, StringComparison.Ordinal);

        // 20 for the assessment, 5 for each of 21 entries, 10 for each of 4 tasks.
        var points = await context.UserPoints.SingleAsync(row => row.UserId == userId);
        Assert.Equal(20 + 5 * 21 + 10 * 4, points.TotalPoints);
        Assert.Equal(2, await context.UserBadges.CountAsync(row => row.UserId == userId));

        Assert.Contains("21", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diary_notes_are_stored_encrypted_and_are_fictional_bulgarian()
    {
        using var factory = CreateFactory();
        var (userId, _) = await CreateUserAsync(factory);

        await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        using var scope = factory.Services.CreateScope();
        var encryption = scope.ServiceProvider.GetRequiredService<IEncryptionService>();

        await using var context = fixture.CreateContext();
        var fridays = await context.JournalEntries
            .Where(row => row.UserId == userId && row.EntryDate.DayOfWeek == DayOfWeek.Friday)
            .ToListAsync();

        Assert.Equal(3, fridays.Count);

        foreach (var entry in fridays)
        {
            Assert.NotNull(entry.EncryptedNote);

            var plain = encryption.Decrypt(entry.EncryptedNote);

            Assert.DoesNotContain(plain, System.Text.Encoding.UTF8.GetString(entry.EncryptedNote), StringComparison.Ordinal);
            Assert.Matches("[Ѐ-ӿ]", plain);
            Assert.True(entry.Craving >= 7);
        }
    }

    [Fact]
    public async Task Two_runs_produce_the_same_data()
    {
        using var factory = CreateFactory();
        var (userId, _) = await CreateUserAsync(factory);

        await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());
        var first = await FingerprintAsync(factory, userId);

        var (exitCode, _) = await RunAsync(factory, "seed-demo", "--reset", "--user-id", userId.ToString());
        var second = await FingerprintAsync(factory, userId);

        Assert.Equal(0, exitCode);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Reset_replaces_the_users_data_and_leaves_other_users_alone()
    {
        using var factory = CreateFactory();
        var (userId, _) = await CreateUserAsync(factory);
        var (otherId, _) = await CreateUserAsync(factory);

        await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        await using (var context = fixture.CreateContext())
        {
            context.JournalEntries.Add(new JournalEntry
            {
                UserId = userId,
                EntryDate = Today.AddDays(-40),
                Mood = 3,
                Craving = 5,
            });
            context.JournalEntries.Add(new JournalEntry
            {
                UserId = otherId,
                EntryDate = Today,
                Mood = 4,
                Craving = 1,
            });

            await context.SaveChangesAsync();
        }

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--reset", "--user-id", userId.ToString());

        Assert.Equal(0, exitCode);
        Assert.Contains("removed", output, StringComparison.Ordinal);

        await using var check = fixture.CreateContext();

        var entries = await check.JournalEntries.Where(row => row.UserId == userId).ToListAsync();
        Assert.Equal(21, entries.Count);
        Assert.DoesNotContain(entries, entry => entry.EntryDate == Today.AddDays(-40));
        Assert.Equal(1, await check.ActionPlans.CountAsync(row => row.UserId == userId));
        Assert.Equal(1, await check.RiskAssessments.CountAsync(row => row.UserId == userId));
        Assert.Equal(1, await check.UserPoints.CountAsync(row => row.UserId == userId));

        Assert.Equal(1, await check.JournalEntries.CountAsync(row => row.UserId == otherId));
        Assert.Equal(0, await check.ProgressSnapshots.CountAsync(row => row.UserId == otherId));
        Assert.Equal(0, await check.UserPoints.CountAsync(row => row.UserId == otherId));
    }

    [Fact]
    public async Task Without_reset_a_user_that_already_has_data_is_refused_and_left_untouched()
    {
        using var factory = CreateFactory();
        var (userId, _) = await CreateUserAsync(factory);

        await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());
        var before = await FingerprintAsync(factory, userId);

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(1, exitCode);
        Assert.Contains("--reset", output, StringComparison.Ordinal);
        Assert.Equal(before, await FingerprintAsync(factory, userId));
    }

    [Fact]
    public async Task Without_the_enabled_flag_nothing_is_seeded()
    {
        using var factory = CreateFactory(enabled: false);
        var (userId, _) = await CreateUserAsync(factory);

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(1, exitCode);
        Assert.Contains("Demo:SeedEnabled", output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.JournalEntries.CountAsync(row => row.UserId == userId));
        Assert.Equal(0, await context.RiskAssessments.CountAsync(row => row.UserId == userId));
    }

    [Fact]
    public async Task The_flag_must_be_exactly_true()
    {
        using var factory = CreateFactory(enabledValue: "yes please");
        var (userId, _) = await CreateUserAsync(factory);

        var (exitCode, _) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task More_than_one_user_without_a_user_id_is_refused_and_lists_the_candidates()
    {
        using var factory = CreateFactory();
        var (first, _) = await CreateUserAsync(factory);
        var (second, _) = await CreateUserAsync(factory);

        var (exitCode, output) = await RunAsync(factory, "seed-demo");

        Assert.Equal(1, exitCode);
        Assert.Contains("--user-id", output, StringComparison.Ordinal);
        Assert.Contains(second.ToString(), output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.JournalEntries.CountAsync(row => row.UserId == first));
        Assert.Equal(0, await context.JournalEntries.CountAsync(row => row.UserId == second));
    }

    [Fact]
    public async Task An_unknown_or_deleted_user_id_is_refused()
    {
        using var factory = CreateFactory();

        var (unknownExit, _) = await RunAsync(factory, "seed-demo", "--user-id", Guid.NewGuid().ToString());
        Assert.Equal(1, unknownExit);

        var deletedId = Guid.NewGuid();
        await using (var context = fixture.CreateContext())
        {
            context.Users.Add(new User { Id = deletedId, IsActive = false, DeletedAt = DateTimeOffset.UtcNow });
            await context.SaveChangesAsync();
        }

        var (deletedExit, _) = await RunAsync(factory, "seed-demo", "--user-id", deletedId.ToString());
        Assert.Equal(1, deletedExit);
    }

    [Fact]
    public async Task With_exactly_one_active_user_that_user_is_the_default_target()
    {
        var connectionString = await CreateIsolatedDatabaseAsync();

        using var factory = new WardlineApiFactory(
            connectionString: connectionString,
            aiHandler: FakeAiService.Unreachable(),
            configurationOverrides: new Dictionary<string, string?> { ["Demo:SeedEnabled"] = "true" });

        var (userId, _) = await CreateUserAsync(factory);

        await using (var context = CreateContext(connectionString))
        {
            // A deleted user is not a candidate.
            context.Users.Add(new User { Id = Guid.NewGuid(), IsActive = false, DeletedAt = DateTimeOffset.UtcNow });
            await context.SaveChangesAsync();
        }

        var (exitCode, output) = await RunAsync(factory, "seed-demo");

        Assert.Equal(0, exitCode);
        Assert.Contains(userId.ToString(), output, StringComparison.Ordinal);

        await using var check = CreateContext(connectionString);
        Assert.Equal(21, await check.JournalEntries.CountAsync(row => row.UserId == userId));
    }

    [Fact]
    public async Task A_database_without_any_user_asks_for_the_app_to_be_launched_once()
    {
        var connectionString = await CreateIsolatedDatabaseAsync();

        using var factory = new WardlineApiFactory(
            connectionString: connectionString,
            aiHandler: FakeAiService.Unreachable(),
            configurationOverrides: new Dictionary<string, string?> { ["Demo:SeedEnabled"] = "true" });

        var (exitCode, output) = await RunAsync(factory, "seed-demo");

        Assert.Equal(1, exitCode);
        Assert.Contains("Launch the app", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_risk_forecast_is_skipped_with_a_message_when_the_ai_service_is_unreachable()
    {
        using var factory = CreateFactory(ai: FakeAiService.Unreachable());
        var (userId, _) = await CreateUserAsync(factory);

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(0, exitCode);
        Assert.Contains("risk forecast:    skipped", output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.RiskPredictions.CountAsync(row => row.UserId == userId));
    }

    [Fact]
    public async Task The_risk_forecast_is_stored_when_the_ai_service_answers()
    {
        using var factory = CreateFactory(ai: FakeAiService.PredictingRisk(daysProvided: 21));
        var (userId, _) = await CreateUserAsync(factory);

        var (exitCode, output) = await RunAsync(factory, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(0, exitCode);
        Assert.Contains("risk forecast:    stored", output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(1, await context.RiskPredictions.CountAsync(row => row.UserId == userId));
    }

    // The real entry point, as a laptop would run it: a child process with only
    // the database, the encryption key and the flag configured (no JWT, AI or
    // email settings), so Program.cs wiring and the minimal configuration are
    // what is tested, not the test host.
    [Fact]
    public async Task The_command_line_works_as_a_separate_process_with_only_the_database_and_key_configured()
    {
        using var factory = CreateFactory();
        var (userId, token) = await CreateUserAsync(factory);
        var encryptionKey = Configuration(factory)["Encryption:Key"]!;

        var refused = await RunProcessAsync(
            factory, enabled: false, encryptionKey, "seed-demo", "--user-id", userId.ToString());
        Assert.Equal(1, refused.ExitCode);
        Assert.Contains("Demo:SeedEnabled", refused.Output, StringComparison.Ordinal);

        var seeded = await RunProcessAsync(
            factory, enabled: true, encryptionKey, "seed-demo", "--user-id", userId.ToString());

        Assert.Equal(0, seeded.ExitCode);
        Assert.Contains("Seeded demo data", seeded.Output, StringComparison.Ordinal);
        Assert.Contains("risk forecast:    skipped", seeded.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(token, seeded.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(encryptionKey, seeded.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.ConnectionString, seeded.Output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(21, await context.JournalEntries.CountAsync(row => row.UserId == userId));
    }

    [Theory]
    [InlineData("--nonsense")]
    [InlineData("--user-id")]
    [InlineData("--user-id=not-a-guid")]
    public async Task A_malformed_command_line_is_rejected_before_anything_runs(string badArgument)
    {
        using var factory = CreateFactory();

        var (exitCode, output) = await RunAsync(factory, "seed-demo", badArgument);

        Assert.Equal(2, exitCode);
        Assert.Contains("Usage:", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_command_lines_start_the_app_normally()
    {
        using var factory = CreateFactory();

        var (_, _) = await CreateUserAsync(factory);
        var writer = new StringWriter();

        Assert.Null(await SeedDemoCommand.RunIfRequestedAsync([], factory.Services, Configuration(factory), writer));
        Assert.Null(await SeedDemoCommand.RunIfRequestedAsync(
            ["--healthcheck", "http://localhost"], factory.Services, Configuration(factory), writer));
        Assert.Equal(string.Empty, writer.ToString());
    }

    private WardlineApiFactory CreateFactory(
        bool enabled = true, string? enabledValue = null, FakeAiService? ai = null) =>
        new(
            connectionString: fixture.ConnectionString,
            aiHandler: ai ?? FakeAiService.Unreachable(),
            configurationOverrides: enabled || enabledValue is not null
                ? new Dictionary<string, string?> { ["Demo:SeedEnabled"] = enabledValue ?? "true" }
                : null);

    private async Task<(int ExitCode, string Output)> RunProcessAsync(
        WardlineApiFactory factory, bool enabled, string encryptionKey, params string[] args)
    {
        var assembly = typeof(Program).Assembly.Location;

        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(assembly)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add(assembly);

        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["Database__ConnectionString"] = fixture.ConnectionString;
        start.Environment["Encryption__Key"] = encryptionKey;

        if (enabled)
        {
            start.Environment["Demo__SeedEnabled"] = "true";
        }

        using var process = System.Diagnostics.Process.Start(start)!;

        var output = await process.StandardOutput.ReadToEndAsync() + await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        return (process.ExitCode, output);
    }

    private static IConfiguration Configuration(WardlineApiFactory factory) =>
        factory.Services.GetRequiredService<IConfiguration>();

    private static async Task<(int ExitCode, string Output)> RunAsync(WardlineApiFactory factory, params string[] args)
    {
        var writer = new StringWriter();

        var exitCode = await SeedDemoCommand.RunIfRequestedAsync(args, factory.Services, Configuration(factory), writer);

        return (Assert.IsType<int>(exitCode), writer.ToString());
    }

    private static async Task<(Guid UserId, string Token)> CreateUserAsync(WardlineApiFactory factory)
    {
        var client = factory.CreateClient();

        var created = await client.PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return (Guid.Parse(profile!.UserId), session.SessionToken);
    }

    // Everything that should be the same on a second run, with dates as offsets
    // from the last diary day so a run on another day still compares equal.
    private async Task<string> FingerprintAsync(WardlineApiFactory factory, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var encryption = scope.ServiceProvider.GetRequiredService<IEncryptionService>();

        await using var context = fixture.CreateContext();

        var entries = await context.JournalEntries
            .Where(row => row.UserId == userId)
            .OrderBy(row => row.EntryDate)
            .ToListAsync();
        var last = entries.Max(entry => entry.EntryDate).DayNumber;

        var lines = new List<string>();

        lines.AddRange(entries.Select(entry => string.Join(
            "|",
            "diary",
            last - entry.EntryDate.DayNumber,
            entry.Mood,
            entry.Craving,
            entry.UsedToday,
            string.Join(",", DiaryTagsEncryption.Decrypt(encryption, entry.EncryptedTriggers).Tags),
            string.Join(",", DiaryTagsEncryption.Decrypt(encryption, entry.EncryptedWhatHelped).Tags),
            entry.EncryptedNote is null ? "-" : encryption.Decrypt(entry.EncryptedNote))));

        var assessment = await context.RiskAssessments.SingleAsync(row => row.UserId == userId);
        lines.Add($"assessment|{assessment.Score}|{assessment.RiskLevel}|{assessment.Answers!.Length}");

        var plan = await context.ActionPlans.Include(row => row.Tasks).SingleAsync(row => row.UserId == userId);
        lines.AddRange(plan.Tasks
            .OrderBy(task => task.DueDate)
            .ThenBy(task => task.Title, StringComparer.Ordinal)
            .Select(task => $"task|{last - task.DueDate!.Value.DayNumber}|{task.Title}|{task.IsCompleted}"));

        lines.AddRange((await context.ProgressSnapshots.Where(row => row.UserId == userId).ToListAsync())
            .OrderBy(row => row.SnapshotDate)
            .Select(row => $"snapshot|{last - row.SnapshotDate.DayNumber}|{row.Mood}|{row.Craving}|{row.TasksCompleted}/{row.TasksTotal}"));

        var insights = await context.DiaryInsights.SingleAsync(row => row.UserId == userId);
        lines.Add($"insights|{insights.Status}|{insights.Insights.ToJson()}");

        var points = await context.UserPoints.SingleAsync(row => row.UserId == userId);
        lines.Add($"points|{points.TotalPoints}|{points.Level}|{await context.UserBadges.CountAsync(row => row.UserId == userId)}");

        return string.Join("\n", lines);
    }

    // A second, empty database in the same container, so "exactly one user" can
    // be tested without the rest of the suite's users.
    private async Task<string> CreateIsolatedDatabaseAsync()
    {
        var name = $"demo_seed_{Guid.NewGuid():N}";

        await using (var admin = new NpgsqlConnection(fixture.ConnectionString))
        {
            await admin.OpenAsync();

            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name }
            .ConnectionString;

        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();

        return connectionString;
    }

    private static WardlineDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<WardlineDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options);
}
