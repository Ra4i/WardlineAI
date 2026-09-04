using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.ActionPlan;

// Mirrors the API's action-plan contracts.
//
// As with the questionnaire, the client holds no copy of the content: every
// task title comes from the server, so the plan library can be reworded or
// extended without shipping a new build.

public sealed record ActionPlan(
    [property: JsonPropertyName("planId")] string PlanId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("riskAssessmentId")] string RiskAssessmentId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("tasks")] IReadOnlyList<ActionPlanTask> Tasks);

public sealed record ActionPlanTask(
    [property: JsonPropertyName("taskId")] string TaskId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("isCompleted")] bool IsCompleted,

    // The day this task is for. Null means undated, which the screen shows
    // among the later tasks rather than pretending it is due today.
    [property: JsonPropertyName("dueDate")] DateOnly? DueDate)
{
    // Ticking tasks off is TASK-013; until then IsCompleted is displayed but
    // never changed from here.
    public bool IsForToday(DateOnly today) => DueDate is { } due && due <= today;
}
