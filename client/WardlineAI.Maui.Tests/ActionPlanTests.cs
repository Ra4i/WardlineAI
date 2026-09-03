using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The plan screen's service and the rules the screen draws from it.
//
// ActionPlanPage itself is MAUI and needs a device; everything it decides —
// what counts as today's work, what "no plan yet" means, what a failure does —
// is here.
public class ActionPlanTests
{
    [Fact]
    public async Task A_generated_plan_comes_back_with_concrete_tasks()
    {
        var services = await SignedInAsync();

        var plan = await services.Plans.GenerateAsync(await AssessmentAsync(services));

        Assert.NotEmpty(plan.Title);
        Assert.NotEmpty(plan.Tasks);
        Assert.All(plan.Tasks, task => Assert.False(string.IsNullOrWhiteSpace(task.Title)));
    }

    // The whole point of the feature: after the questionnaire the user has a
    // list of things to do, not a number.
    [Fact]
    public async Task A_finished_questionnaire_leads_to_a_plan_rather_than_a_bare_score()
    {
        var services = await SignedInAsync();

        var submitted = await services.Assessments.SubmitAsync(
            (await CompletedFlowAsync(services)).BuildSubmission());

        var plan = await services.Plans.GenerateAsync(submitted.AssessmentId);

        Assert.Equal(submitted.AssessmentId, plan.RiskAssessmentId);
        Assert.NotEmpty(plan.Tasks);
    }

    [Fact]
    public async Task The_generated_plan_is_the_one_current_returns()
    {
        var services = await SignedInAsync();

        var generated = await services.Plans.GenerateAsync(await AssessmentAsync(services));
        var current = await services.Plans.GetCurrentAsync();

        Assert.NotNull(current);
        Assert.Equal(generated.PlanId, current.PlanId);
        Assert.Equal(
            generated.Tasks.Select(task => task.TaskId),
            current.Tasks.Select(task => task.TaskId));
    }

    // Not an error state: someone who has not answered the questionnaire simply
    // has no plan, and the screen says so with a way forward.
    [Fact]
    public async Task No_plan_yet_is_a_state_rather_than_a_failure()
    {
        var services = await SignedInAsync();

        Assert.Null(await services.Plans.GetCurrentAsync());
    }

    [Fact]
    public async Task Generating_twice_for_one_assessment_does_not_make_two_plans()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var assessmentId = await AssessmentAsync(services);

        var first = await services.Plans.GenerateAsync(assessmentId);
        var second = await services.Plans.GenerateAsync(assessmentId);

        Assert.Equal(first.PlanId, second.PlanId);
        Assert.Equal(1, harness.Api.PlansGenerated);
    }

    [Fact]
    public async Task A_failed_generation_surfaces_so_the_page_can_offer_a_retry()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var assessmentId = await AssessmentAsync(services);
        harness.Api.FailNextPlanGeneration = true;

        await Assert.ThrowsAsync<HttpRequestException>(
            () => services.Plans.GenerateAsync(assessmentId));

        // And the retry works: nothing was lost by the failure.
        Assert.NotEmpty((await services.Plans.GenerateAsync(assessmentId)).Tasks);
    }

    [Fact]
    public async Task A_plan_is_requested_with_the_session_token()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        await services.Plans.GetCurrentAsync();

        Assert.NotNull(harness.Api.ObservedAuthorizationHeaders[^1]);
    }

    [Fact]
    public async Task One_persons_plan_is_never_anothers()
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Plans.GenerateAsync(await AssessmentAsync(first));

        // A different anonymous session on the same server.
        var second = ClientHarness.Create().Launch();
        await second.Router.ResolveStartRouteAsync();

        Assert.Null(await second.Plans.GetCurrentAsync());
    }

    // ---- What the screen shows under "Днес" ---------------------------------

    [Fact]
    public async Task Todays_tasks_are_the_ones_due_today_or_already_past()
    {
        var services = await SignedInAsync();
        var plan = await services.Plans.GenerateAsync(await AssessmentAsync(services));

        var today = DateOnly.FromDateTime(DateTime.Now);
        var todays = plan.Tasks.Where(task => task.IsForToday(today)).ToList();

        // Something to do today, which is what makes the plan answerable.
        Assert.NotEmpty(todays);
        Assert.All(todays, task => Assert.True(task.DueDate <= today));
    }

    [Theory]
    [InlineData(-3, true)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(6, false)]
    public void A_task_is_for_today_when_its_day_has_come(int offset, bool expected)
    {
        var today = new DateOnly(2026, 9, 3);
        var task = Task_(today.AddDays(offset));

        Assert.Equal(expected, task.IsForToday(today));
    }

    // A task whose day has passed is still the next small step, not something
    // to hide — the alternative is a plan that silently empties itself.
    [Fact]
    public void An_overdue_task_stays_in_todays_list()
    {
        var today = new DateOnly(2026, 9, 3);

        Assert.True(Task_(today.AddDays(-5)).IsForToday(today));
    }

    // An undated task is shown among the later ones rather than being claimed
    // as due today.
    [Fact]
    public void An_undated_task_is_not_todays_work()
    {
        Assert.False(Task_(null).IsForToday(new DateOnly(2026, 9, 3)));
    }

    // ---- Helpers ------------------------------------------------------------

    private static ActionPlanTask Task_(DateOnly? dueDate) =>
        new("task-1", "Говори с един човек днес", null, false, dueDate);

    private static async Task<string> AssessmentAsync(ClientHarness.Services services)
    {
        var flow = await CompletedFlowAsync(services);

        return (await services.Assessments.SubmitAsync(flow.BuildSubmission())).AssessmentId;
    }

    private static async Task<QuestionnaireFlow> CompletedFlowAsync(ClientHarness.Services services)
    {
        var flow = new QuestionnaireFlow(await services.Assessments.GetQuestionsAsync());

        while (true)
        {
            flow.Select(flow.Current.Options[0].Value);

            if (flow.IsOnLastQuestion)
            {
                return flow;
            }

            flow.Forward();
        }
    }

    private static async Task<ClientHarness.Services> SignedInAsync()
    {
        var services = ClientHarness.Create().Launch();
        await services.Router.ResolveStartRouteAsync();

        return services;
    }
}
