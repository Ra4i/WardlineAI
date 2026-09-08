using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WardlineAI.Api.Tests;

// TASK-027's other verification line: automatic completion given a mapped
// event. Assignment variety is ChallengeSelectionTests' job, pure and
// database-free — these tests are about the read endpoint and the event
// wiring, so they go through the real HTTP surface the same way
// GamificationTests does for TASK-026.
[Collection(nameof(PostgresCollection))]
public class ChallengeTests(PostgresFixture fixture)
{
    // Seeded in this task — see SeedData.
    private static readonly Guid LogMoodTemplateId = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c01");
    private static readonly Guid CompleteTwoTasksTemplateId = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c03");

    [Fact]
    public async Task A_fresh_account_is_assigned_between_one_and_three_challenges_today()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var challenges = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");

        Assert.InRange(challenges!.Count, 1, 3);
        Assert.All(challenges, challenge => Assert.False(challenge.IsCompleted));
    }

    // The on-demand assignment path (EnsureAssignedAsync) must not assign a
    // second time for a day already assigned — the same idempotency
    // AwardPointsAsync and EvaluateBadgesAsync guarantee for their own events.
    [Fact]
    public async Task Requesting_challenges_twice_the_same_day_returns_the_same_set()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);

        var first = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var second = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");

        Assert.Equal(
            first!.Select(challenge => challenge.ChallengeId).OrderBy(id => id),
            second!.Select(challenge => challenge.ChallengeId).OrderBy(id => id));
    }

    [Fact]
    public async Task Saving_a_diary_entry_completes_a_challenge_mapped_to_that_event()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await AssignAsync(userId, LogMoodTemplateId, today);

        await CreateDiaryEntryAsync(client);

        var challenges = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var logMood = challenges!.Single(challenge => challenge.Code == "log_mood_today");

        Assert.True(logMood.IsCompleted);
        Assert.Equal(1, logMood.Progress);
    }

    [Fact]
    public async Task A_challenge_requiring_multiple_occurrences_completes_only_once_the_count_is_reached()
    {
        var ai = Chain();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, aiHandler: ai);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);
        var plan = await PlanAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await AssignAsync(userId, CompleteTwoTasksTemplateId, today);

        await CompleteAsync(client, plan.Tasks[0].TaskId);

        var afterOne = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var challengeAfterOne = afterOne!.Single(challenge => challenge.Code == "complete_two_tasks_today");

        Assert.False(challengeAfterOne.IsCompleted);
        Assert.Equal(1, challengeAfterOne.Progress);

        await CompleteAsync(client, plan.Tasks[1].TaskId);

        var afterTwo = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var challengeAfterTwo = afterTwo!.Single(challenge => challenge.Code == "complete_two_tasks_today");

        Assert.True(challengeAfterTwo.IsCompleted);
        Assert.Equal(2, challengeAfterTwo.Progress);
    }

    // complete_two_tasks_today is mapped to ActionPlanTaskCompleted, not
    // DiaryEntryLogged — a diary entry must never advance it. The
    // declarative event match is the whole of what keeps these two event
    // streams from bleeding into each other.
    [Fact]
    public async Task An_event_never_advances_a_challenge_mapped_to_a_different_event()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await AssignAsync(userId, CompleteTwoTasksTemplateId, today);

        await CreateDiaryEntryAsync(client);

        var challenges = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var challenge = challenges!.Single(c => c.Code == "complete_two_tasks_today");

        Assert.False(challenge.IsCompleted);
        Assert.Equal(0, challenge.Progress);
    }

    // A completed challenge stays completed — the query that finds
    // "today's incomplete challenges for this event" must exclude it, not
    // merely leave it counted past its requirement.
    [Fact]
    public async Task An_already_completed_challenge_does_not_keep_accumulating_progress()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await AssignAsync(userId, LogMoodTemplateId, today);

        await CreateDiaryEntryAsync(client);
        await CreateDiaryEntryAsync(client);

        var challenges = await client.GetFromJsonAsync<List<ChallengeResponse>>("/gamification/challenges");
        var logMood = challenges!.Single(challenge => challenge.Code == "log_mood_today");

        Assert.True(logMood.IsCompleted);
        Assert.Equal(1, logMood.Progress);
    }

    [Fact]
    public async Task Challenges_endpoint_requires_a_session()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var response = await factory.CreateClient().GetAsync("/gamification/challenges");

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- Helpers ------------------------------------------------------------

    private const string PlanTitle = "Първата крачка: седмица с малки промени";

    private static FakeAiService Chain() =>
        FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(FakeAiService.Planning(
                PlanTitle,
                ("Говори с един човек днес", 0),
                ("Раздвижи се 20 минути", 1),
                ("Запиши три реда в дневника", 2)));

    // Assigns one specific template directly, bypassing the random pick in
    // ChallengeAssignmentService — these tests are about what an event does
    // to an assignment that exists, not about which templates a random
    // sweep happened to choose.
    private async Task AssignAsync(Guid userId, Guid templateId, DateOnly day)
    {
        await using var context = fixture.CreateContext();

        context.DailyChallengeAssignments.Add(new DailyChallengeAssignment
        {
            UserId = userId,
            ChallengeTemplateId = templateId,
            AssignedDate = day,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });

        await context.SaveChangesAsync();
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
