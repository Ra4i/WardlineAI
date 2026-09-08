using System.Net;
using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.ActionPlan;

// The two calls the plan screen makes. Same arrangement as the other services:
// requests go through WardlineApiClient, so the session token is attached by
// the pipeline and nothing here touches it.
public sealed class ActionPlanService(WardlineApiClient api)
{
    // The plan the user is working through, or null if they have none yet.
    //
    // Null rather than an exception for the 404: "no plan yet" is an ordinary
    // state for anyone who has not finished a questionnaire, not a failure the
    // screen should report as one.
    public async Task<ActionPlan?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.GetAsync("/action-plans/current", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<ActionPlan>(cancellationToken);
    }

    // Generates the plan for a completed assessment.
    //
    // Safe to call twice: the API returns the plan that already exists for that
    // assessment rather than generating a second one, so a retry after a
    // dropped connection cannot leave the user with two plans.
    public async Task<ActionPlan> GenerateAsync(
        string riskAssessmentId, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync(
            $"/action-plans/generate/{riskAssessmentId}", content: null, cancellationToken);

        response.EnsureSuccessStatusCode();

        var plan = await response.Content.ReadFromJsonAsync<ActionPlan>(cancellationToken);

        return plan?.Tasks is { Count: > 0 }
            ? plan

            // The API substitutes its own fallback tasks rather than returning
            // an empty plan, so this should be unreachable — but a plan screen
            // with nothing on it is the one thing this feature must never show,
            // and the caller turns this into a retry rather than a blank list.
            : throw new InvalidOperationException("The API returned a plan with no tasks.");
    }

    // Ticks a task off, and takes it back. Idempotent on the server, so a
    // double tap or a retry after a dropped connection is harmless here too.
    public async Task<ActionPlanTask> CompleteAsync(string taskId, CancellationToken cancellationToken = default) =>
        await PatchAsync($"/action-plan-tasks/{taskId}/complete", cancellationToken);

    public async Task<ActionPlanTask> UncompleteAsync(string taskId, CancellationToken cancellationToken = default) =>
        await PatchAsync($"/action-plan-tasks/{taskId}/uncomplete", cancellationToken);

    private async Task<ActionPlanTask> PatchAsync(string route, CancellationToken cancellationToken)
    {
        using var response = await api.Http.PatchAsync(route, content: null, cancellationToken);

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ActionPlanTask>(cancellationToken))!;
    }
}
