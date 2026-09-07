using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// TASK-016's backend half: the nightly rollup, and GET /progress.
//
// What a chart does with a snapshot is TASK-017's concern. What is tested here
// is everything this backend owns: that a rerun for a day it already wrote
// updates rather than duplicates, that a missing signal is a null column
// rather than a skipped row or a fabricated zero, and that a range only ever
// returns the caller's own days within it.
[Collection(nameof(PostgresCollection))]
public class ProgressRollupTests(PostgresFixture fixture)
{
    // ---- Idempotency ---------------------------------------------------------

    // The spec's verification case, stated plainly: the rollup run twice for
    // one day leaves exactly one row.
    [Fact]
    public async Task Rolling_up_the_same_day_twice_leaves_exactly_one_row()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);

        await RollUpAsync(factory, Today());
        await RollUpAsync(factory, Today());

        await using var context = fixture.CreateContext();

        Assert.Single(await context.ProgressSnapshots
            .Where(row => row.UserId == userId && row.SnapshotDate == Today())
            .ToListAsync());
    }

    // A rerun does not just avoid a duplicate — it reflects what changed since
    // the first run, which is the whole point of an idempotent update rather
    // than an idempotent no-op.
    [Fact]
    public async Task A_rerun_updates_the_existing_row_rather_than_ignoring_new_data()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);
        var plan = await PlanAsync(client);

        await RollUpAsync(factory, Today());

        var firstPass = await SnapshotAsync(userId, Today());
        Assert.Equal(0, firstPass.TasksCompleted);

        var todayTask = plan.Tasks.Single(task => task.DueDate == Today());
        await CompleteAsync(client, todayTask.TaskId);

        await RollUpAsync(factory, Today());

        var secondPass = await SnapshotAsync(userId, Today());
        Assert.Equal(1, secondPass.TasksCompleted);
        Assert.Equal(firstPass.Id, secondPass.Id);
    }

    // ---- Missing signals are nulls, not skipped rows or fabricated zeros ----

    [Fact]
    public async Task A_day_with_only_a_diary_entry_has_null_task_figures()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client, new { mood = 4, craving = 2, usedToday = false });

        await RollUpAsync(factory, Today());

        var snapshot = await SnapshotAsync(userId, Today());

        Assert.Equal(4, snapshot.Mood);
        Assert.Equal(2, snapshot.Craving);
        Assert.False(snapshot.UsedToday);
        Assert.Null(snapshot.TasksCompleted);
        Assert.Null(snapshot.TasksTotal);
    }

    [Fact]
    public async Task A_day_with_only_a_task_due_has_null_diary_figures()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await PlanAsync(client);

        await RollUpAsync(factory, Today());

        var snapshot = await SnapshotAsync(userId, Today());

        Assert.Null(snapshot.Mood);
        Assert.Null(snapshot.Craving);
        Assert.Null(snapshot.UsedToday);
        Assert.NotNull(snapshot.TasksTotal);
    }

    // A user with neither a diary entry nor a task due that day gets no row at
    // all — there is nothing this app expected of them that day to leave a
    // gap in.
    [Fact]
    public async Task A_user_with_no_signal_that_day_gets_no_row()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await RollUpAsync(factory, Today());

        await using var context = fixture.CreateContext();

        Assert.False(await context.ProgressSnapshots.AnyAsync(row => row.UserId == userId));
    }

    // usedToday is true the moment any entry that day used, regardless of what
    // the rest of the day's entries say — a streak breaks on the event, not on
    // the average.
    [Fact]
    public async Task Any_entry_reporting_use_marks_the_day_as_used()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client, new { mood = 2, craving = 8, usedToday = true, clientEntryId = "a" });
        await CreateEntryAsync(client, new { mood = 4, craving = 2, usedToday = false, clientEntryId = "b" });

        await RollUpAsync(factory, Today());

        var snapshot = await SnapshotAsync(userId, Today());

        Assert.True(snapshot.UsedToday);

        // And still an honest average of the two entries' scales.
        Assert.Equal(3, snapshot.Mood);
        Assert.Equal(5, snapshot.Craving);
    }

    // Task totals count every plan a user has had, not only the active one —
    // a superseded plan's tasks were real homework on the day they were due.
    [Fact]
    public async Task Tasks_due_under_a_superseded_plan_still_count()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await PlanAsync(client);

        // A second questionnaire supersedes the first plan but does not erase
        // what was due today under it.
        await PlanAsync(client);

        await RollUpAsync(factory, Today());

        var snapshot = await SnapshotAsync(userId, Today());

        Assert.Equal(2, snapshot.TasksTotal);
    }

    // ---- GET /progress ---------------------------------------------------------

    [Fact]
    public async Task Progress_requires_a_session()
    {
        using var factory = CreateFactory();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync("/progress")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_range_is_refused()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.GetAsync("/progress?range=1y");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Omitting_the_range_defaults_to_thirty_days()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var progress = await ProgressAsync(client, "/progress");

        Assert.Equal(ProgressRanges.ThirtyDays, progress.Range);
    }

    // The verification case: a 7-day window returns exactly the snapshots that
    // fall inside the last seven days, none from outside it.
    [Fact]
    public async Task A_seven_day_range_returns_the_correct_day_count()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        // Inside the window: today and six days ago (the window is inclusive of
        // today, so this is exactly seven days).
        await WriteSnapshotAsync(userId, Today());
        await WriteSnapshotAsync(userId, Today().AddDays(-6));

        // Outside it.
        await WriteSnapshotAsync(userId, Today().AddDays(-7));
        await WriteSnapshotAsync(userId, Today().AddDays(-30));

        var progress = await ProgressAsync(client, "/progress?range=7d");

        Assert.Equal(2, progress.Snapshots.Count);
        Assert.All(progress.Snapshots, snapshot => Assert.True(snapshot.Date >= Today().AddDays(-6)));
    }

    [Fact]
    public async Task A_ninety_day_range_reaches_snapshots_a_thirty_day_range_cannot()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await WriteSnapshotAsync(userId, Today().AddDays(-60));

        var thirty = await ProgressAsync(client, "/progress?range=30d");
        var ninety = await ProgressAsync(client, "/progress?range=90d");

        Assert.Empty(thirty.Snapshots);
        Assert.Single(ninety.Snapshots);
    }

    [Fact]
    public async Task Snapshots_come_back_oldest_first()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await WriteSnapshotAsync(userId, Today());
        await WriteSnapshotAsync(userId, Today().AddDays(-3));
        await WriteSnapshotAsync(userId, Today().AddDays(-1));

        var progress = await ProgressAsync(client, "/progress?range=7d");

        Assert.Equal(
            progress.Snapshots.Select(snapshot => snapshot.Date).Order(),
            progress.Snapshots.Select(snapshot => snapshot.Date));
    }

    // A day with no snapshot row is simply absent — not sent back as a row of
    // nulls padded in to fill the window.
    [Fact]
    public async Task Days_with_no_snapshot_are_absent_rather_than_padded()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await WriteSnapshotAsync(userId, Today());

        var progress = await ProgressAsync(client, "/progress?range=7d");

        Assert.Single(progress.Snapshots);
    }

    [Fact]
    public async Task Only_the_users_own_snapshots_are_returned()
    {
        using var factory = CreateFactory();

        var stranger = await SignedInAsync(factory);
        await WriteSnapshotAsync(await UserIdAsync(stranger), Today());

        var client = await SignedInAsync(factory);

        var progress = await ProgressAsync(client, "/progress?range=30d");

        Assert.Empty(progress.Snapshots);
    }

    // ---- Helpers ---------------------------------------------------------------

    // Plan generation calls /score-risk and then /generate-plan even when
    // nothing in a test cares what either answers — a fake stands in for both
    // so PlanAsync succeeds without reaching the real AI service.
    private WardlineApiFactory CreateFactory() =>
        new(connectionString: fixture.ConnectionString, aiHandler: Chain());

    private static FakeAiService Chain() =>
        FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(FakeAiService.Planning(
                "Първата крачка",
                ("Говори с един човек днес", 0),
                ("Раздвижи се 20 минути", 1),
                ("Запиши три реда в дневника", 2)));

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<int> RollUpAsync(WardlineApiFactory factory, DateOnly day)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider
            .GetRequiredService<ProgressRollupService>()
            .RollUpDayAsync(day);
    }

    private async Task<ProgressSnapshot> SnapshotAsync(Guid userId, DateOnly day)
    {
        await using var context = fixture.CreateContext();

        return await context.ProgressSnapshots
            .SingleAsync(row => row.UserId == userId && row.SnapshotDate == day);
    }

    // Writes a row directly, bypassing the rollup — what the range filter is
    // tested against should not depend on the aggregation being correct too.
    private async Task WriteSnapshotAsync(Guid userId, DateOnly day)
    {
        await using var context = fixture.CreateContext();

        context.ProgressSnapshots.Add(new ProgressSnapshot
        {
            UserId = userId,
            SnapshotDate = day,
            Mood = 3,
        });

        await context.SaveChangesAsync();
    }

    private static async Task<ProgressResponse> ProgressAsync(HttpClient client, string url)
    {
        var progress = await client.GetFromJsonAsync<ProgressResponse>(url);

        Assert.NotNull(progress);

        return progress;
    }

    private static async Task CompleteAsync(HttpClient client, string taskId)
    {
        var response = await client.PatchAsync($"/action-plan-tasks/{taskId}/complete", null);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<ActionPlanResponse> PlanAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        var answers = questions!.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[0].Value })
            .ToArray();

        var submitted = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        submitted.EnsureSuccessStatusCode();

        var assessment = await submitted.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        var generated = await client.PostAsync($"/action-plans/generate/{assessment!.AssessmentId}", null);
        generated.EnsureSuccessStatusCode();

        return (await generated.Content.ReadFromJsonAsync<ActionPlanResponse>())!;
    }

    private static async Task<DiaryEntryResponse> CreateEntryAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync(
            "/diary-entries", body ?? new { mood = 3, craving = 3, usedToday = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var entry = await response.Content.ReadFromJsonAsync<DiaryEntryResponse>();

        Assert.NotNull(entry);

        return entry;
    }

    private static async Task<Guid> UserIdAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    private static async Task<HttpClient> SignedInAsync(
        WardlineApiFactory factory, string? mode = UserModes.Problem)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        if (mode is not null)
        {
            var chosen = await client.PatchAsJsonAsync("/profile/mode", new { mode });
            chosen.EnsureSuccessStatusCode();
        }

        return client;
    }
}
