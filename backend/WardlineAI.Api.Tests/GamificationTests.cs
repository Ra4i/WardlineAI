using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

// TASK-026's two verification lines: points are awarded per trigger event,
// and re-running badge evaluation never double-awards.
[Collection(nameof(PostgresCollection))]
public class GamificationTests(PostgresFixture fixture)
{
    // ---- Points, one per documented trigger ----------------------------------

    [Fact]
    public async Task Completing_a_task_awards_the_documented_points()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        // PlanAsync itself submits an assessment, which already earned its
        // own points — the baseline is read after that, so this test is only
        // about what completing the task adds on top.
        var before = (await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points"))!.TotalPoints;

        await CompleteAsync(client, plan.Tasks[0].TaskId);

        var after = (await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points"))!.TotalPoints;
        Assert.Equal(GamificationPointValues.TaskCompleted, after - before);
    }

    // Idempotent completion, idempotent points: re-completing an
    // already-completed task must not award a second batch.
    [Fact]
    public async Task Completing_an_already_completed_task_does_not_award_points_twice()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await CompleteAsync(client, plan.Tasks[0].TaskId);
        var afterFirst = (await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points"))!.TotalPoints;

        await CompleteAsync(client, plan.Tasks[0].TaskId);
        var afterSecond = (await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points"))!.TotalPoints;

        Assert.Equal(afterFirst, afterSecond);
    }

    [Fact]
    public async Task Saving_a_diary_entry_awards_the_documented_points()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        await CreateDiaryEntryAsync(client);

        var points = await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points");
        Assert.Equal(GamificationPointValues.DiaryEntrySaved, points!.TotalPoints);
    }

    [Fact]
    public async Task Completing_an_assessment_awards_the_documented_points()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        await SubmitAssessmentAsync(client);

        var points = await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points");
        Assert.Equal(GamificationPointValues.AssessmentCompleted, points!.TotalPoints);
    }

    [Fact]
    public async Task Points_accumulate_across_different_kinds_of_events()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        await CreateDiaryEntryAsync(client);
        await SubmitAssessmentAsync(client);

        var points = await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points");
        Assert.Equal(
            GamificationPointValues.DiaryEntrySaved + GamificationPointValues.AssessmentCompleted,
            points!.TotalPoints);
    }

    [Fact]
    public async Task A_fresh_account_has_zero_points()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var points = await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points");

        Assert.Equal(0, points!.TotalPoints);
        Assert.Equal(1, points.Level);
        Assert.Equal(30, points.PointsToNextLevel);
    }

    // ---- Levels (TASK-028): the endpoint reports what GamificationLevels
    // computes, not a column that could drift from it ---------------------

    [Fact]
    public async Task Reaching_a_level_threshold_updates_the_reported_level()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);

        // The assessment PlanAsync submits already earns AssessmentCompleted
        // (20); completing one task adds TaskCompleted (10) — 30 total,
        // exactly GamificationLevels' second threshold.
        var plan = await PlanAsync(client);
        await CompleteAsync(client, plan.Tasks[0].TaskId);

        var points = await client.GetFromJsonAsync<UserPointsResponse>("/gamification/points");

        Assert.Equal(30, points!.TotalPoints);
        Assert.Equal(2, points.Level);
        Assert.Equal(45, points.PointsToNextLevel);
    }

    // ---- Badges: award conditions -----------------------------------------

    [Fact]
    public async Task The_first_diary_entry_earns_first_journal_entry()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        await CreateDiaryEntryAsync(client);

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.Contains(badges!, badge => badge.Code == "first_journal_entry");
    }

    [Fact]
    public async Task Adding_a_trusted_contact_earns_trusted_circle()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Contact", phoneNumber = "555-0100" });
        response.EnsureSuccessStatusCode();

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.Contains(badges!, badge => badge.Code == "trusted_circle");
    }

    [Fact]
    public async Task Triggering_sos_earns_reached_out()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var response = await client.PostAsync("/sos-events", null);
        response.EnsureSuccessStatusCode();

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.Contains(badges!, badge => badge.Code == "reached_out");
    }

    [Fact]
    public async Task Completing_every_task_in_a_plan_earns_first_action_plan_completed()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        foreach (var task in plan.Tasks)
        {
            await CompleteAsync(client, task.TaskId);
        }

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.Contains(badges!, badge => badge.Code == "first_action_plan_completed");
    }

    // A plan with tasks left undone must not look completed.
    [Fact]
    public async Task An_unfinished_plan_does_not_earn_first_action_plan_completed()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await CompleteAsync(client, plan.Tasks[0].TaskId);

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.DoesNotContain(badges!, badge => badge.Code == "first_action_plan_completed");
    }

    // Seven calendar-consecutive days of journaling, backdated the same way
    // TaskAdaptationTests backdates task due-dates — the create endpoint
    // always stamps "today", so reaching a week takes direct rows.
    [Fact]
    public async Task Seven_consecutive_days_of_journaling_earns_the_streak_badge()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);

        await using (var context = fixture.CreateContext())
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            for (var day = 0; day < 7; day++)
            {
                context.JournalEntries.Add(new JournalEntry
                {
                    UserId = userId,
                    EntryDate = today.AddDays(-day),
                    Mood = 3,
                    Craving = 3,
                    UsedToday = false,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow,
                });
            }

            await context.SaveChangesAsync();
        }

        // One more real event to trigger evaluation — the rows above were
        // written directly and skip the controller's own evaluation call.
        await CreateDiaryEntryAsync(client);

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.Contains(badges!, badge => badge.Code == "seven_day_streak");
    }

    [Fact]
    public async Task A_broken_run_of_days_does_not_earn_the_streak_badge()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);

        await using (var context = fixture.CreateContext())
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            // Four days, a gap, then two more — never seven in a row.
            foreach (var offset in new[] { 0, 1, 2, 3, 5, 6 })
            {
                context.JournalEntries.Add(new JournalEntry
                {
                    UserId = userId,
                    EntryDate = today.AddDays(-offset),
                    Mood = 3,
                    Craving = 3,
                    UsedToday = false,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow,
                });
            }

            await context.SaveChangesAsync();
        }

        await CreateDiaryEntryAsync(client);

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");
        Assert.DoesNotContain(badges!, badge => badge.Code == "seven_day_streak");
    }

    // ---- Idempotency: TASK-026's other verification line -----------------

    [Fact]
    public async Task Re_evaluating_after_a_badge_is_already_earned_does_not_award_it_twice()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);

        await CreateDiaryEntryAsync(client);
        await CreateDiaryEntryAsync(client);
        await CreateDiaryEntryAsync(client);

        await using var context = fixture.CreateContext();
        var awards = await context.UserBadges
            .Where(userBadge => userBadge.UserId == userId)
            .ToListAsync();

        var firstEntryAwards = awards.Count(a => a.BadgeId == FirstJournalEntryBadgeId);
        Assert.Equal(1, firstEntryAwards);
    }

    // The unique (user_id, badge_id) index, exercised directly: two
    // concurrent evaluations racing to insert the same badge must not both
    // succeed — app logic alone is not what TASK-026 asks to rely on here.
    [Fact]
    public async Task The_database_refuses_a_duplicate_user_badge_row_even_bypassing_the_service()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);

        await using var context = fixture.CreateContext();

        context.UserBadges.Add(new UserBadge
        {
            UserId = userId,
            BadgeId = FirstJournalEntryBadgeId,
            AwardedAt = DateTimeOffset.UtcNow,
        });
        await context.SaveChangesAsync();

        context.UserBadges.Add(new UserBadge
        {
            UserId = userId,
            BadgeId = FirstJournalEntryBadgeId,
            AwardedAt = DateTimeOffset.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task A_fresh_account_has_no_badges()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var badges = await client.GetFromJsonAsync<List<BadgeResponse>>("/gamification/badges");

        Assert.Empty(badges!);
    }

    [Fact]
    public async Task Gamification_endpoints_require_a_session()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var points = await factory.CreateClient().GetAsync("/gamification/points");
        var badges = await factory.CreateClient().GetAsync("/gamification/badges");

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, points.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, badges.StatusCode);
    }

    // ---- Helpers ------------------------------------------------------------

    // Seeded in TASK-002 — see SeedData.
    private static readonly Guid FirstJournalEntryBadgeId = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01");

    private const string PlanTitle = "Първата крачка: седмица с малки промени";

    private static FakeAiService Chain() =>
        FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(FakeAiService.Planning(
                PlanTitle,
                ("Говори с един човек днес", 0),
                ("Раздвижи се 20 минути", 1),
                ("Запиши три реда в дневника", 2)));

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

    private static async Task SubmitAssessmentAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        var answers = questions!.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[0].Value })
            .ToArray();

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        response.EnsureSuccessStatusCode();
    }

    private static async Task CreateDiaryEntryAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/diary-entries", new
        {
            mood = 3,
            craving = 3,
            usedToday = false,
            triggers = Array.Empty<string>(),
            whatHelped = Array.Empty<string>(),
            note = (string?)null,
            clientEntryId = Guid.NewGuid().ToString(),
        });

        response.EnsureSuccessStatusCode();
    }

    private static async Task<Guid> UserIdOfAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var mode = await client.PatchAsJsonAsync("/profile/mode", new { mode = UserModes.Problem });
        mode.EnsureSuccessStatusCode();

        return client;
    }
}
