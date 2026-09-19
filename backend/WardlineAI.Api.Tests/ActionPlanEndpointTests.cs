using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

// generate → persist → fetch, with the AI service mocked at the transport.
//
// What a plan contains is the AI service's business and its pytest suite's to
// check. What is tested here is everything this backend owns: that tasks land
// as individual rows, that a failure still yields a usable plan, and that one
// user's plan is only ever their own.
[Collection(nameof(PostgresCollection))]
public class ActionPlanEndpointTests(PostgresFixture fixture)
{
    private const string Title = "Първата крачка: седмица с малки промени";

    private static FakeAiService Planning() =>
        FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(FakeAiService.Planning(
                Title,
                ("Говори с един човек днес", 0),
                ("Раздвижи се 20 минути", 1),
                ("Запиши три реда в дневника", 2)));

    private WardlineApiFactory CreateFactory(HttpMessageHandler? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai ?? Planning());

    // ---- The flow that works ------------------------------------------------

    [Fact]
    public async Task A_scored_assessment_produces_a_plan_with_tasks()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        Assert.Equal(Title, plan.Title);
        Assert.Equal(ActionPlanStatuses.Active, plan.Status);
        Assert.Equal(3, plan.Tasks.Count);
    }

    // The technical requirement: individual rows, never one blob, so TASK-013
    // can track and adapt each task on its own.
    [Fact]
    public async Task Each_task_is_its_own_row()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        await using var context = fixture.CreateContext();
        var rows = await context.ActionPlanTasks
            .Where(task => task.ActionPlanId == Guid.Parse(plan.PlanId))
            .ToListAsync();

        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.False(string.IsNullOrWhiteSpace(row.Title)));

        // Each has its own id and its own completion flag — the two things
        // per-task tracking needs.
        Assert.Equal(3, rows.Select(row => row.Id).Distinct().Count());
        Assert.All(rows, row => Assert.False(row.IsCompleted));
    }

    [Fact]
    public async Task Each_task_is_dated_from_its_day_in_the_plan()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Something to do today, which is what makes the plan answerable.
        Assert.Contains(plan.Tasks, task => task.DueDate == today);

        // And in order, so the list opens with today rather than Thursday.
        Assert.Equal(plan.Tasks.Select(task => task.DueDate).Order(), plan.Tasks.Select(task => task.DueDate));
    }

    [Fact]
    public async Task The_generated_plan_is_kept_whole_alongside_the_rows()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        await using var context = fixture.CreateContext();
        var row = await context.ActionPlans.SingleAsync(p => p.Id == Guid.Parse(plan.PlanId));

        var structure = JsonSerializer.Deserialize<JsonElement>(row.Structure!);

        Assert.Equal(ActionPlanSources.AiService, structure.GetProperty("source").GetString());
        Assert.Equal(3, structure.GetProperty("plan").GetProperty("tasks").GetArrayLength());
    }

    [Fact]
    public async Task The_plan_comes_back_from_current()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var generated = await GenerateAsync(client, await ScoredAssessmentAsync(client));
        var current = await CurrentAsync(client);

        Assert.Equal(generated.PlanId, current.PlanId);
        Assert.Equal(
            generated.Tasks.Select(task => task.Title),
            current.Tasks.Select(task => task.Title));
    }

    // The user's level and mode are what the AI service personalises on, so
    // both must actually reach it.
    [Fact]
    public async Task The_assessments_level_and_the_users_mode_are_forwarded()
    {
        var plans = FakeAiService.Planning(Title, ("Говори с един човек днес", 0));
        var ai = FakeAiService.Scoring(80, RiskLevels.High).ThenPlanning(plans);

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        await SetModeAsync(client, UserModes.Parent);

        // Answered at every question's worst option, so the real ScoringService
        // — not a fake — genuinely reads this assessment as high.
        await GenerateAsync(client, await WorstScoredAssessmentAsync(client));

        var request = plans.LastRequest();

        Assert.Equal(RiskLevels.High, request.GetProperty("level").GetString());
        Assert.Equal(UserModes.Parent, request.GetProperty("mode").GetString());
    }

    // Personalisation depends on it, and passing an empty breakdown would
    // quietly reduce every plan to level-and-mode.
    [Fact]
    public async Task The_scoring_breakdown_is_forwarded_with_real_ratios()
    {
        var plans = FakeAiService.Planning(Title, ("Говори с един човек днес", 0));
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate).ThenPlanning(plans);

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        // Every question answered at its lowest option except substance use,
        // answered at its highest — the real ScoringService then reports that
        // dimension's ratio as exactly 1.0.
        var assessmentId = await SubmitDrivenByAsync(client, RiskDimensions.SubstanceUseFrequency);
        await GenerateAsync(client, assessmentId);

        var breakdown = plans.LastRequest().GetProperty("breakdown");

        Assert.Equal(
            1.0,
            breakdown.GetProperty(RiskDimensions.SubstanceUseFrequency).GetProperty("ratio").GetDouble());
    }

    // ---- When generation fails ----------------------------------------------

    [Theory]
    [InlineData("unreachable")]
    [InlineData("refused")]
    [InlineData("empty")]
    public async Task A_failed_generation_still_gives_the_user_concrete_tasks(string failure)
    {
        var plans = failure switch
        {
            "unreachable" => FakeAiService.Unreachable(),
            "refused" => FakeAiService.Failing(HttpStatusCode.InternalServerError),
            _ => FakeAiService.Returning(new { title = "", tasks = Array.Empty<object>() }),
        };

        using var factory = CreateFactory(
            FakeAiService.Scoring(45, RiskLevels.Moderate).ThenPlanning(plans));
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        // Never an empty plan screen.
        Assert.NotEmpty(plan.Tasks);
        Assert.All(plan.Tasks, task => Assert.False(string.IsNullOrWhiteSpace(task.Title)));
        Assert.False(string.IsNullOrWhiteSpace(plan.Title));
    }

    [Fact]
    public async Task A_fallback_plan_records_that_it_is_one()
    {
        using var factory = CreateFactory(
            FakeAiService.Scoring(45, RiskLevels.Moderate).ThenPlanning(FakeAiService.Unreachable()));
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        await using var context = fixture.CreateContext();
        var row = await context.ActionPlans.SingleAsync(p => p.Id == Guid.Parse(plan.PlanId));

        // Distinguishable from a generated plan without guessing from contents.
        Assert.Equal(
            ActionPlanSources.Fallback,
            JsonSerializer.Deserialize<JsonElement>(row.Structure!).GetProperty("source").GetString());
    }

    [Fact]
    public async Task A_fallback_plans_tasks_are_stored_as_rows_too()
    {
        using var factory = CreateFactory(
            FakeAiService.Scoring(45, RiskLevels.Moderate).ThenPlanning(FakeAiService.Unreachable()));
        var client = await SignedInAsync(factory);

        var plan = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        await using var context = fixture.CreateContext();

        Assert.Equal(
            plan.Tasks.Count,
            await context.ActionPlanTasks.CountAsync(task => task.ActionPlanId == Guid.Parse(plan.PlanId)));
    }

    // ---- What cannot produce a plan -----------------------------------------

    [Fact]
    public async Task An_unscored_assessment_has_no_plan_to_generate()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var assessmentId = await SubmitAsync(client);

        // Every submission is scored synchronously now, so there is no path
        // through the API that leaves a row pending — this simulates the
        // defensive edge case directly, the same way
        // TaskAdaptationTests.A_plan_from_an_unscored_assessment_is_left_alone
        // does for the adaptation side of this same guard.
        await using (var context = fixture.CreateContext())
        {
            var assessment = await context.RiskAssessments
                .SingleAsync(row => row.Id == Guid.Parse(assessmentId));

            assessment.RiskLevel = RiskLevels.Pending;

            await context.SaveChangesAsync();
        }

        var response = await client.PostAsync($"/action-plans/generate/{assessmentId}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_user_without_a_mode_is_asked_to_choose_one()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory, chooseMode: false);

        var response = await client.PostAsync(
            $"/action-plans/generate/{await ScoredAssessmentAsync(client)}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_persons_assessment_cannot_be_planned_from()
    {
        using var factory = CreateFactory();
        var owner = await SignedInAsync(factory);
        var assessmentId = await ScoredAssessmentAsync(owner);

        var stranger = await SignedInAsync(factory);
        var response = await stranger.PostAsync($"/action-plans/generate/{assessmentId}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_user_with_no_plan_yet_gets_a_not_found()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/action-plans/current")).StatusCode);
    }

    [Fact]
    public async Task Plans_require_a_session()
    {
        using var factory = CreateFactory();
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/action-plans/current")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsync($"/action-plans/generate/{Guid.NewGuid()}", null)).StatusCode);
    }

    [Fact]
    public async Task One_persons_plan_is_never_anothers()
    {
        using var factory = CreateFactory();

        var first = await SignedInAsync(factory);
        var firstPlan = await GenerateAsync(first, await ScoredAssessmentAsync(first));

        var second = await SignedInAsync(factory);
        var secondPlan = await GenerateAsync(second, await ScoredAssessmentAsync(second));

        Assert.NotEqual(firstPlan.PlanId, secondPlan.PlanId);
        Assert.Equal(firstPlan.PlanId, (await CurrentAsync(first)).PlanId);
    }

    // ---- Generating more than once ------------------------------------------

    [Fact]
    public async Task Generating_twice_for_one_assessment_returns_the_same_plan()
    {
        var ai = Planning();
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var assessmentId = await ScoredAssessmentAsync(client);
        var first = await GenerateAsync(client, assessmentId);

        var response = await client.PostAsync($"/action-plans/generate/{assessmentId}", null);
        var second = await ReadPlanAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(first.PlanId, second.PlanId);

        // The AI service was asked once, not twice.
        Assert.Equal(1, ai.PlanCalls);
    }

    // A second questionnaire means a new plan, and only one can be current.
    [Fact]
    public async Task A_new_plan_supersedes_the_last_one()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var first = await GenerateAsync(client, await ScoredAssessmentAsync(client));
        var second = await GenerateAsync(client, await ScoredAssessmentAsync(client));

        Assert.NotEqual(first.PlanId, second.PlanId);
        Assert.Equal(second.PlanId, (await CurrentAsync(client)).PlanId);

        await using var context = fixture.CreateContext();
        var superseded = await context.ActionPlans.SingleAsync(p => p.Id == Guid.Parse(first.PlanId));

        // Kept, not deleted: its tasks are a record of what someone was asked
        // to do and what they completed.
        Assert.Equal(ActionPlanStatuses.Superseded, superseded.Status);
        Assert.NotEmpty(await context.ActionPlanTasks.Where(t => t.ActionPlanId == superseded.Id).ToListAsync());
    }

    // ---- Helpers ------------------------------------------------------------

    private static async Task<ActionPlanResponse> GenerateAsync(HttpClient client, string assessmentId)
    {
        var response = await client.PostAsync($"/action-plans/generate/{assessmentId}", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadPlanAsync(response);
    }

    private static async Task<ActionPlanResponse> CurrentAsync(HttpClient client) =>
        await ReadPlanAsync(await client.GetAsync("/action-plans/current"));

    private static async Task<ActionPlanResponse> ReadPlanAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();

        var plan = await response.Content.ReadFromJsonAsync<ActionPlanResponse>();

        Assert.NotNull(plan);

        return plan;
    }

    // A submitted assessment, every question answered with its lowest (least
    // concerning) option. Submission scores it in the same request — real
    // scoring now, not a fake — which is why this reads "low", not whatever a
    // test used to configure a fake to say.
    private static Task<string> ScoredAssessmentAsync(HttpClient client) => SubmitAsync(client);

    private static async Task<string> SubmitAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        Assert.NotNull(questions);

        var answers = questions.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[0].Value })
            .ToArray();

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        response.EnsureSuccessStatusCode();

        var submitted = await response.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        return submitted!.AssessmentId;
    }

    // Every question answered with its highest (most concerning) option —
    // full marks on the real ScoringService reads "high", deterministically.
    private static async Task<string> WorstScoredAssessmentAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        Assert.NotNull(questions);

        var answers = questions.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[^1].Value })
            .ToArray();

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        response.EnsureSuccessStatusCode();

        var submitted = await response.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        return submitted!.AssessmentId;
    }

    // Every question answered at its lowest option, except the named
    // dimension's, answered at its highest — so that dimension's real ratio
    // is exactly 1.0 and every other dimension's is exactly 0.0.
    private static async Task<string> SubmitDrivenByAsync(HttpClient client, string drivingDimension)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        Assert.NotNull(questions);

        var answers = questions.Questions
            .Select(question => new
            {
                questionId = question.Id,
                value = question.Dimension == drivingDimension
                    ? question.Options[^1].Value
                    : question.Options[0].Value,
            })
            .ToArray();

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        response.EnsureSuccessStatusCode();

        var submitted = await response.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        return submitted!.AssessmentId;
    }

    private static async Task SetModeAsync(HttpClient client, string mode)
    {
        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });
        response.EnsureSuccessStatusCode();
    }

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory, bool chooseMode = true)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        if (chooseMode)
        {
            await SetModeAsync(client, UserModes.Problem);
        }

        return client;
    }
}
