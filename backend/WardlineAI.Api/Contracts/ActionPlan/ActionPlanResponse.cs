using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.ActionPlan;

// A user's plan and its tasks, as the plan screen renders them.
//
// Tasks come back as a list of individual items, each with its own id, because
// each one is its own row: TASK-013 tracks and adapts them one at a time, and a
// client that received a single blob would have nothing to tick off.
public sealed record ActionPlanResponse(
    [property: JsonPropertyName("planId")] string PlanId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("status")] string Status,

    // Which assessment this plan was generated from, so the client can tell a
    // plan for the run just completed from an older one.
    [property: JsonPropertyName("riskAssessmentId")] string RiskAssessmentId,

    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("tasks")] IReadOnlyList<ActionPlanTaskResponse> Tasks);

public sealed record ActionPlanTaskResponse(
    [property: JsonPropertyName("taskId")] string TaskId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("isCompleted")] bool IsCompleted,

    // The day this task is for. The client shows today's tasks first, which is
    // what makes the plan answerable rather than a week of homework.
    [property: JsonPropertyName("dueDate")] DateOnly? DueDate);
