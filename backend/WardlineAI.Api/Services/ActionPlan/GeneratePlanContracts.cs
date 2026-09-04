using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.ActionPlan;

// The wire contract with the Python AI service's POST /generate-plan.

public sealed record GeneratePlanRequest(
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("mode")] string Mode,

    // The breakdown from POST /score-risk, forwarded whole. It is what makes
    // two plans at the same level differ according to what each person
    // actually reported, so it is recomputed at generation time rather than
    // being left out.
    [property: JsonPropertyName("breakdown")] IReadOnlyDictionary<string, RiskScoreDimension> Breakdown);

// The plan as the AI service produces it. The backend stores this document
// whole on action_plans.structure and also fans its tasks out into individual
// action_plan_tasks rows — the rows are what TASK-013 tracks and adapts; the
// document is the record of what was generated and why.
public sealed record GeneratedPlan(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("mode")] string Mode,
    [property: JsonPropertyName("days")] int Days,
    [property: JsonPropertyName("tasks")] IReadOnlyList<GeneratedPlanTask> Tasks);

public sealed record GeneratedPlanTask(
    [property: JsonPropertyName("templateId")] string TemplateId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("tag")] string Tag,
    [property: JsonPropertyName("dimension")] string? Dimension,

    // Days from the start of the plan; 0 is today.
    [property: JsonPropertyName("dayOffset")] int DayOffset);
