using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// The nightly sweep, and the trigger that does not wait for it.
//
// What the next tasks should be is the AI service's decision, and its pytest
// suite is where "a high-completion history earns a harder batch" is proved.
// Nothing here re-tests that. What is tested here is everything this backend
// owns: that the job appends rows at all, that it forwards a history worth
// adapting on, that it stops when it should, and that a failure over there
// leaves the plan on someone's screen exactly as it was.
//
// The sweep is driven through RunOnceAsync rather than by waiting for 3am. It is
// the same code path the schedule takes — the timer is the only thing skipped —
// which is what makes the behaviour testable at all.
//
// One consequence of the shared container: a sweep is global, so it also picks
// up plans left behind by the other tests in this collection. Every assertion
// below is therefore about a named plan's own rows rather than about how many
// plans the sweep touched, which would depend on what ran before it.
[Collection(nameof(PostgresCollection))]
public class TaskAdaptationTests(PostgresFixture fixture)
{
    // ---- The job appends tasks ----------------------------------------------

    // The spec's backend requirement, stated as plainly as it can be.
    [Fact]
    public async Task The_scheduled_job_appends_tasks_to_an_active_plan()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        var appended = await SweepAsync(factory);

        Assert.True(appended >= 1, "the sweep adapted nothing at all");

        var tasks = await TasksAsync(plan.PlanId);

        Assert.Equal(plan.Tasks.Count + 2, tasks.Count);
        Assert.Contains(tasks, task => task.Title == "Покани някого на разходка");
        Assert.Contains(tasks, task => task.Title == "Легни един час по-рано");
    }

    // Appended rows are ordinary task rows: their own id, not complete, and
    // carrying what they came from so the next adaptation can read them back.
    [Fact]
    public async Task Appended_tasks_are_rows_like_any_other()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await SweepAsync(factory);

        var appended = (await TasksAsync(plan.PlanId))
            .Where(task => task.Title == "Покани някого на разходка")
            .ToList();

        var task = Assert.Single(appended);

        Assert.False(task.IsCompleted);
        Assert.Null(task.CompletedAt);
        Assert.Equal("покани-някого-на-разходка", task.TemplateId);
        Assert.Equal("routine", task.Tag);
        Assert.NotNull(task.DueDate);
    }

    // A batch extends the plan rather than piling onto days that already have
    // something on them — otherwise a nightly job would turn today into a wall
    // of homework, which is what spreading tasks out exists to avoid.
    [Fact]
    public async Task Appended_tasks_are_dated_after_the_plans_last_task()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        var lastBefore = plan.Tasks.Max(task => task.DueDate);

        await SweepAsync(factory);

        var appended = (await TasksAsync(plan.PlanId))
            .Where(task => task.TemplateId is "покани-някого-на-разходка" or "легни-един-час-по-рано");

        Assert.All(appended, task => Assert.True(task.DueDate > lastBefore));
    }

    [Fact]
    public async Task The_plan_records_when_it_was_last_adapted()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        Assert.Null((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);

        await SweepAsync(factory);

        Assert.NotNull((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);
    }

    // ---- What the AI service is told ----------------------------------------
    //
    // Driven through the on-demand trigger rather than the sweep. Both reach
    // the same TaskAdaptationService, but a sweep over a shared database also
    // adapts other tests' plans, and the request captured last would then not
    // reliably be the one this test set up.

    [Fact]
    public async Task The_users_level_and_mode_are_forwarded()
    {
        var ai = Chain(FakeAiService.Scoring(80, RiskLevels.High));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory, UserModes.Parent);

        // Answered at every question's worst option, so the real
        // ScoringService — not a fake — genuinely reads this assessment as
        // high, and that is what ends up stored on the row adaptation reads.
        await WorstPlanAsync(client);

        await AdaptAsync(client);

        var request = Adaptation(ai);

        Assert.Equal(RiskLevels.High, request.GetProperty("level").GetString());
        Assert.Equal(UserModes.Parent, request.GetProperty("mode").GetString());
    }

    // The history is the whole input. A completion the backend failed to
    // forward is a task the AI service reads as missed, which is precisely the
    // reading that makes the next batch easier when it should not be.
    [Fact]
    public async Task Completed_tasks_are_forwarded_as_completed()
    {
        var ai = Chain();

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        // Only day 0 has arrived, so it is the only task in the history.
        var today = plan.Tasks.Single(task => task.DueDate == Today());

        await CompleteAsync(client, today.TaskId);
        await AdaptAsync(client);

        var history = Adaptation(ai).GetProperty("history").EnumerateArray().ToList();

        var record = Assert.Single(history);

        // The real PlanGeneratorService's first task for a low-risk, problem-
        // mode plan with no dimension standing out — see PlanGeneratorServiceTests
        // for why this is deterministically what ranks first.
        Assert.True(record.GetProperty("completed").GetBoolean());
        Assert.Equal("talk-to-one-person", record.GetProperty("templateId").GetString());
        Assert.Equal("connection", record.GetProperty("tag").GetString());
    }

    // A plan's unstarted days are not misses. Forwarding them would report
    // someone who is merely early as someone who is failing.
    [Fact]
    public async Task Tasks_whose_day_has_not_arrived_are_left_out_of_the_history()
    {
        var ai = Chain();

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await AdaptAsync(client);

        var history = Adaptation(ai).GetProperty("history").EnumerateArray().ToList();

        // Several tasks in the plan, spread one per day starting today —
        // only today's has arrived, so only it is history.
        Assert.True(plan.Tasks.Count > 1);
        Assert.Single(history);
        Assert.False(history[0].GetProperty("completed").GetBoolean());
    }

    // Oldest first, because that is the only notion of time the AI service has:
    // it reads "most recent" off the end of the list rather than from a date.
    [Fact]
    public async Task The_history_arrives_oldest_first()
    {
        var ai = Chain();

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        // Backdate the plan's tasks so all of them count as history, in a
        // known order, without waiting days for it.
        await BackdateAsync(plan.PlanId);

        // Read before adapting: the batch appends rows that were never part of
        // the history it was chosen from.
        var expected = (await TasksAsync(plan.PlanId))
            .OrderBy(task => task.DueDate)
            .Select(task => task.TemplateId)
            .ToList();

        await AdaptAsync(client);

        var history = Adaptation(ai)
            .GetProperty("history")
            .EnumerateArray()
            .Select(record => record.GetProperty("templateId").GetString())
            .ToList();

        Assert.Equal(plan.Tasks.Count, history.Count);
        Assert.Equal(expected, history);
    }

    // A second questionnaire supersedes a plan but does not reset the person:
    // a fortnight of missed tasks is still the truest thing known about what
    // they can take on this week.
    [Fact]
    public async Task History_spans_the_users_earlier_plans_too()
    {
        var ai = Chain();

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var first = await PlanAsync(client);
        await BackdateAsync(first.PlanId);

        var second = await PlanAsync(client);
        await BackdateAsync(second.PlanId);

        await AdaptAsync(client);

        var history = Adaptation(ai).GetProperty("history").EnumerateArray().Count();

        Assert.Equal(first.Tasks.Count + second.Tasks.Count, history);
    }

    // ---- When the job leaves a plan alone -----------------------------------

    [Fact]
    public async Task A_plan_is_not_adapted_twice_in_one_night()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await SweepAsync(factory);

        var afterFirst = (await TasksAsync(plan.PlanId)).Count;
        var stampedAt = (await PlanRowAsync(plan.PlanId)).LastAdaptedAt;

        Assert.True(afterFirst > plan.Tasks.Count, "the first sweep appended nothing");

        // A retried deployment, or the job coming round again an hour later.
        await SweepAsync(factory);

        Assert.Equal(afterFirst, (await TasksAsync(plan.PlanId)).Count);
        Assert.Equal(stampedAt, (await PlanRowAsync(plan.PlanId)).LastAdaptedAt);
    }

    [Fact]
    public async Task A_plan_adapted_days_ago_is_due_again()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await SweepAsync(factory);

        var afterFirst = (await TasksAsync(plan.PlanId)).Count;

        await AdaptedAtAsync(plan.PlanId, DateTimeOffset.UtcNow.AddDays(-2));

        await SweepAsync(factory);

        Assert.True((await TasksAsync(plan.PlanId)).Count > afterFirst);
    }

    // The ceiling that keeps a plan from outrunning its owner. Without it a
    // nightly job adds days faster than they pass.
    [Fact]
    public async Task A_plan_already_dated_past_the_horizon_is_left_alone()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await using (var context = fixture.CreateContext())
        {
            var task = await context.ActionPlanTasks
                .FirstAsync(row => row.ActionPlanId == Guid.Parse(plan.PlanId));

            task.DueDate = Today().AddDays(30);

            await context.SaveChangesAsync();
        }

        await SweepAsync(factory);

        Assert.Equal(plan.Tasks.Count, (await TasksAsync(plan.PlanId)).Count);
        Assert.Null((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);
    }

    [Fact]
    public async Task A_superseded_plan_is_not_adapted()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var first = await PlanAsync(client);
        await PlanAsync(client);

        await SweepAsync(factory);

        // Its tasks are a record of what someone was asked to do; nothing is
        // added to a list they have moved on from.
        Assert.Equal(first.Tasks.Count, (await TasksAsync(first.PlanId)).Count);
    }

    // ---- When the AI service cannot answer ----------------------------------

    // MUST NOT BREAK: the plan on someone's screen. A batch that did not arrive
    // is invisible to its owner; a plan that lost its tasks is not.
    [Fact]
    public async Task An_unreachable_ai_service_leaves_the_plan_exactly_as_it_was()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(Plan())
            .ThenAdapting(FakeAiService.Unreachable());

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await SweepAsync(factory);

        Assert.Equal(plan.Tasks.Count, (await TasksAsync(plan.PlanId)).Count);

        // Not stamped: tomorrow's sweep should treat this plan as still owed a
        // batch rather than as one that has had its turn.
        Assert.Null((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);

        // And the screen still renders.
        Assert.Equal(plan.Tasks.Count, (await CurrentAsync(client)).Tasks.Count);
    }

    // An empty batch is the one answer the AI service promises never to give.
    // Getting one means something over there is wrong, so it is refused rather
    // than stored as a night on which the plan silently did not move.
    [Fact]
    public async Task An_empty_batch_is_refused_rather_than_stored()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(Plan())
            .ThenAdapting(FakeAiService.AdaptingWithNothing());

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        await SweepAsync(factory);

        Assert.Equal(plan.Tasks.Count, (await TasksAsync(plan.PlanId)).Count);
        Assert.Null((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);
    }

    // One plan's problem is not the rest of the night's.
    [Fact]
    public async Task A_plan_that_cannot_be_adapted_does_not_cost_everyone_else_theirs()
    {
        using var factory = CreateFactory();

        // A plan whose owner has no mode. Adapting it would mean guessing who
        // the tasks are for, which is how a parent gets handed tasks meant for
        // their child — so it is skipped, and the sweep carries on.
        var stalled = await PlanAsync(await SignedInAsync(factory));
        await ClearModeAsync(stalled.PlanId);

        var adaptable = await PlanAsync(await SignedInAsync(factory));

        await SweepAsync(factory);

        Assert.Equal(stalled.Tasks.Count, (await TasksAsync(stalled.PlanId)).Count);
        Assert.True((await TasksAsync(adaptable.PlanId)).Count > adaptable.Tasks.Count);
    }

    // An assessment that never scored has no level, and adapting toward a level
    // nobody measured would be a guess dressed as advice.
    [Fact]
    public async Task A_plan_from_an_unscored_assessment_is_left_alone()
    {
        using var factory = CreateFactory();
        var plan = await PlanAsync(await SignedInAsync(factory));

        await using (var context = fixture.CreateContext())
        {
            var assessment = await context.RiskAssessments
                .SingleAsync(row => row.Id == Guid.Parse(plan.RiskAssessmentId));

            assessment.RiskLevel = RiskLevels.Pending;

            await context.SaveChangesAsync();
        }

        await SweepAsync(factory);

        Assert.Equal(plan.Tasks.Count, (await TasksAsync(plan.PlanId)).Count);
        Assert.Null((await PlanRowAsync(plan.PlanId)).LastAdaptedAt);
    }

    // ---- The on-demand trigger ----------------------------------------------

    [Fact]
    public async Task The_trigger_grows_the_plan_now_and_returns_the_whole_thing()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        var adapted = await AdaptAsync(client);

        Assert.Equal(plan.PlanId, adapted.PlanId);
        Assert.Equal(plan.Tasks.Count + 2, adapted.Tasks.Count);

        // Still ordered by the day they are for, so the list opens with today.
        Assert.Equal(
            adapted.Tasks.Select(task => task.DueDate).Order(),
            adapted.Tasks.Select(task => task.DueDate));
    }

    // Someone who asked for this is not the nightly sweep coming round twice.
    [Fact]
    public async Task The_trigger_is_not_held_back_by_the_nightly_interval()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        await PlanAsync(client);

        await SweepAsync(factory);

        var first = (await CurrentAsync(client)).Tasks.Count;
        var adapted = await AdaptAsync(client);

        Assert.True(adapted.Tasks.Count > first);
    }

    [Fact]
    public async Task The_trigger_reports_no_plan_rather_than_inventing_one()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.PostAsync("/action-plans/current/adapt", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_trigger_requires_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().PostAsync("/action-plans/current/adapt", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // An unreachable service is not an error the user should be shown: they are
    // owed a working list, not a message about a background feature.
    [Fact]
    public async Task The_trigger_still_returns_the_plan_when_the_ai_service_is_down()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(Plan())
            .ThenAdapting(FakeAiService.Unreachable());

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);

        var adapted = await AdaptAsync(client);

        Assert.Equal(plan.PlanId, adapted.PlanId);
        Assert.Equal(plan.Tasks.Count, adapted.Tasks.Count);
    }

    [Fact]
    public async Task The_trigger_only_ever_touches_the_callers_own_plan()
    {
        using var factory = CreateFactory();

        var owner = await SignedInAsync(factory);
        var theirs = await PlanAsync(owner);

        var stranger = await SignedInAsync(factory);
        var strangersPlan = await PlanAsync(stranger);

        await AdaptAsync(stranger);

        Assert.Equal(theirs.Tasks.Count, (await TasksAsync(theirs.PlanId)).Count);
        Assert.True((await TasksAsync(strangersPlan.PlanId)).Count > strangersPlan.Tasks.Count);
    }

    // ---- Helpers ------------------------------------------------------------

    private const string Title = "Първата крачка: седмица с малки промени";

    private static FakeAiService Plan() =>
        FakeAiService.Planning(
            Title,
            ("Говори с един човек днес", 0),
            ("Раздвижи се 20 минути", 1),
            ("Запиши три реда в дневника", 2));

    private static FakeAiService Adapt() =>
        FakeAiService.Adapting(
            "advance",
            1.0,
            ("Покани някого на разходка", 0),
            ("Легни един час по-рано", 1));

    // One handler for all three routes, which is what a plan's life actually
    // exercises: score, generate, then adapt.
    private static FakeAiService Chain(FakeAiService? scoring = null) =>
        (scoring ?? FakeAiService.Scoring(45, RiskLevels.Moderate))
            .ThenPlanning(Plan())
            .ThenAdapting(Adapt());

    private WardlineApiFactory CreateFactory(HttpMessageHandler? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai ?? Chain());

    // One sweep, through the same method the schedule calls.
    private static async Task<int> SweepAsync(WardlineApiFactory factory)
    {
        // CreateClient first: the host is built lazily, and the job is resolved
        // from the running application rather than a separate container.
        factory.CreateClient();

        return await factory.Services
            .GetRequiredService<DailyTaskAdaptationJob>()
            .RunOnceAsync();
    }

    // The last body sent to /adapt-tasks, parsed.
    private static JsonElement Adaptation(FakeAiService ai)
    {
        Assert.True(ai.AdaptCalls > 0, "the backend never called /adapt-tasks");

        return JsonSerializer.Deserialize<JsonElement>(ai.AdaptRequests[^1]);
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private async Task<List<ActionPlanTask>> TasksAsync(string planId)
    {
        await using var context = fixture.CreateContext();

        return await context.ActionPlanTasks
            .Where(task => task.ActionPlanId == Guid.Parse(planId))
            .ToListAsync();
    }

    private async Task<ActionPlan> PlanRowAsync(string planId)
    {
        await using var context = fixture.CreateContext();

        return await context.ActionPlans.SingleAsync(plan => plan.Id == Guid.Parse(planId));
    }

    // Leaves the plan's owner with no mode chosen.
    private async Task ClearModeAsync(string planId)
    {
        await using var context = fixture.CreateContext();

        var plan = await context.ActionPlans.SingleAsync(row => row.Id == Guid.Parse(planId));
        var user = await context.Users.SingleAsync(row => row.Id == plan.UserId);

        user.Mode = null;

        await context.SaveChangesAsync();
    }

    private async Task AdaptedAtAsync(string planId, DateTimeOffset when)
    {
        await using var context = fixture.CreateContext();

        var plan = await context.ActionPlans.SingleAsync(row => row.Id == Guid.Parse(planId));
        plan.LastAdaptedAt = when;

        await context.SaveChangesAsync();
    }

    // Moves a plan's tasks into the past so they all count as history, keeping
    // their order. Faster and steadier than waiting three days for it.
    private async Task BackdateAsync(string planId)
    {
        await using var context = fixture.CreateContext();

        var tasks = await context.ActionPlanTasks
            .Where(task => task.ActionPlanId == Guid.Parse(planId))
            .OrderBy(task => task.DueDate)
            .ToListAsync();

        var day = Today().AddDays(-(tasks.Count + 1));

        foreach (var task in tasks)
        {
            task.DueDate = day;
            day = day.AddDays(1);
        }

        await context.SaveChangesAsync();
    }

    private static async Task CompleteAsync(HttpClient client, string taskId)
    {
        var response = await client.PatchAsync($"/action-plan-tasks/{taskId}/complete", null);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<ActionPlanResponse> AdaptAsync(HttpClient client) =>
        await ReadPlanAsync(await client.PostAsync("/action-plans/current/adapt", null));

    private static async Task<ActionPlanResponse> CurrentAsync(HttpClient client) =>
        await ReadPlanAsync(await client.GetAsync("/action-plans/current"));

    private static async Task<ActionPlanResponse> ReadPlanAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();

        var plan = await response.Content.ReadFromJsonAsync<ActionPlanResponse>();

        Assert.NotNull(plan);

        return plan;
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

    // Every question answered at its highest (most concerning) option, so the
    // real ScoringService reads this assessment as high, deterministically.
    private static async Task<ActionPlanResponse> WorstPlanAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        var answers = questions!.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[^1].Value })
            .ToArray();

        var submitted = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        submitted.EnsureSuccessStatusCode();

        var assessment = await submitted.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        var generated = await client.PostAsync($"/action-plans/generate/{assessment!.AssessmentId}", null);
        generated.EnsureSuccessStatusCode();

        return (await generated.Content.ReadFromJsonAsync<ActionPlanResponse>())!;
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
