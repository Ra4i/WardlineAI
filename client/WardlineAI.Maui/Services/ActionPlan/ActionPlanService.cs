using System.Net;
using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.ActionPlan;

public sealed class ActionPlanService(WardlineApiClient api)
{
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

    public async Task<ActionPlan> GenerateAsync(
        string riskAssessmentId, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync(
            $"/action-plans/generate/{riskAssessmentId}", content: null, cancellationToken);

        response.EnsureSuccessStatusCode();

        var plan = await response.Content.ReadFromJsonAsync<ActionPlan>(cancellationToken);

        return plan?.Tasks is { Count: > 0 }
            ? plan

            : throw new InvalidOperationException("The API returned a plan with no tasks.");
    }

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
