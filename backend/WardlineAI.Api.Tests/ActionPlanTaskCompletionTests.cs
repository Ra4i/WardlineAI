using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class ActionPlanTaskCompletionTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Completing_a_task_marks_it_done_and_records_when()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        var before = DateTimeOffset.UtcNow;
        var completed = await CompleteAsync(client, task.TaskId);
        var after = DateTimeOffset.UtcNow;

        Assert.True(completed.IsCompleted);

        var row = await RowAsync(task.TaskId);

        Assert.True(row.IsCompleted);
        Assert.NotNull(row.CompletedAt);
        Assert.InRange(row.CompletedAt.Value, before.AddSeconds(-5), after.AddSeconds(5));
    }

    [Fact]
    public async Task Completing_twice_keeps_the_original_timestamp()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        await CompleteAsync(client, task.TaskId);
        var first = (await RowAsync(task.TaskId)).CompletedAt;

        var again = await CompleteAsync(client, task.TaskId);

        Assert.True(again.IsCompleted);
        Assert.Equal(first, (await RowAsync(task.TaskId)).CompletedAt);
    }

    [Fact]
    public async Task Undoing_a_completion_clears_both_the_flag_and_the_time()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        await CompleteAsync(client, task.TaskId);
        var undone = await UncompleteAsync(client, task.TaskId);

        Assert.False(undone.IsCompleted);

        var row = await RowAsync(task.TaskId);

        Assert.False(row.IsCompleted);

        Assert.Null(row.CompletedAt);
    }

    [Fact]
    public async Task Undoing_a_task_that_was_never_completed_is_not_an_error()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        var undone = await UncompleteAsync(client, task.TaskId);

        Assert.False(undone.IsCompleted);
        Assert.Null((await RowAsync(task.TaskId)).CompletedAt);
    }

    [Fact]
    public async Task A_task_can_be_completed_again_after_being_undone()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        await CompleteAsync(client, task.TaskId);
        await UncompleteAsync(client, task.TaskId);
        await CompleteAsync(client, task.TaskId);

        var row = await RowAsync(task.TaskId);

        Assert.True(row.IsCompleted);
        Assert.NotNull(row.CompletedAt);
    }

    [Fact]
    public async Task A_completion_shows_on_the_plan_without_disturbing_the_rest()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var plan = await PlanAsync(client);
        var done = plan.Tasks[0];

        await CompleteAsync(client, done.TaskId);

        var current = await CurrentAsync(client);

        Assert.Equal(
            plan.Tasks.Select(task => task.TaskId),
            current.Tasks.Select(task => task.TaskId));

        Assert.True(current.Tasks.Single(task => task.TaskId == done.TaskId).IsCompleted);
        Assert.All(
            current.Tasks.Where(task => task.TaskId != done.TaskId),
            task => Assert.False(task.IsCompleted));
    }

    [Fact]
    public async Task Someone_elses_task_is_not_found()
    {
        using var factory = CreateFactory();

        var owner = await SignedInAsync(factory);
        var task = (await PlanAsync(owner)).Tasks[0];

        var stranger = await SignedInAsync(factory);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.PatchAsync($"/action-plan-tasks/{task.TaskId}/complete", null)).StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.PatchAsync($"/action-plan-tasks/{task.TaskId}/uncomplete", null)).StatusCode);

        Assert.False((await RowAsync(task.TaskId)).IsCompleted);
    }

    [Fact]
    public async Task A_task_that_does_not_exist_is_not_found()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.PatchAsync(
            $"/action-plan-tasks/{Guid.NewGuid()}/complete", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Completing_requires_a_session()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var task = (await PlanAsync(client)).Tasks[0];

        var anonymous = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PatchAsync($"/action-plan-tasks/{task.TaskId}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task A_task_on_a_superseded_plan_can_still_be_completed()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var first = await PlanAsync(client);
        await PlanAsync(client);

        await using var context = fixture.CreateContext();
        var superseded = await context.ActionPlans.SingleAsync(p => p.Id == Guid.Parse(first.PlanId));

        Assert.Equal(ActionPlanStatuses.Superseded, superseded.Status);

        var completed = await CompleteAsync(client, first.Tasks[0].TaskId);

        Assert.True(completed.IsCompleted);
    }

    private const string Title = "Първата крачка: седмица с малки промени";

    private WardlineApiFactory CreateFactory() =>
        new(
            connectionString: fixture.ConnectionString,
            aiHandler: FakeAiService.Scoring(45, RiskLevels.Moderate)
                .ThenPlanning(FakeAiService.Planning(
                    Title,
                    ("Говори с един човек днес", 0),
                    ("Раздвижи се 20 минути", 1),
                    ("Запиши три реда в дневника", 2))));

    private static async Task<ActionPlanTaskResponse> CompleteAsync(HttpClient client, string taskId) =>
        await ReadTaskAsync(await client.PatchAsync($"/action-plan-tasks/{taskId}/complete", null));

    private static async Task<ActionPlanTaskResponse> UncompleteAsync(HttpClient client, string taskId) =>
        await ReadTaskAsync(await client.PatchAsync($"/action-plan-tasks/{taskId}/uncomplete", null));

    private static async Task<ActionPlanTaskResponse> ReadTaskAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();

        var task = await response.Content.ReadFromJsonAsync<ActionPlanTaskResponse>();

        Assert.NotNull(task);

        return task;
    }

    private async Task<ActionPlanTask> RowAsync(string taskId)
    {
        await using var context = fixture.CreateContext();

        return await context.ActionPlanTasks.SingleAsync(task => task.Id == Guid.Parse(taskId));
    }

    private static async Task<ActionPlanResponse> CurrentAsync(HttpClient client)
    {
        var response = await client.GetAsync("/action-plans/current");
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ActionPlanResponse>())!;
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
