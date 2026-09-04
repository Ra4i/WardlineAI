using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.ActionPlan;

// The wire contract with the Python AI service's POST /adapt-tasks.
//
// The division of labour is the same as it is for plan generation: over there
// decides what the next tasks are, this backend decides where they are stored.
// Nothing in this file contains a task title.

public sealed record AdaptTasksRequest(
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("mode")] string Mode,

    // The user's recent tasks, oldest first. Only tasks whose day has passed
    // belong here: a plan's unstarted days are not misses, and sending them
    // would read as a fortnight of failure to someone who is simply early.
    [property: JsonPropertyName("history")] IReadOnlyList<TaskCompletionRecord> History);

public sealed record TaskCompletionRecord(
    [property: JsonPropertyName("completed")] bool Completed,

    // Null for a row created before adaptation existed. The AI service counts
    // the record toward the completion rate either way — whether someone did
    // the thing is known even when which thing it was has been lost.
    [property: JsonPropertyName("templateId")] string? TemplateId,
    [property: JsonPropertyName("tag")] string? Tag);

// The next batch of tasks, as the AI service chose them.
public sealed record AdaptedTasks(
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("mode")] string Mode,

    // Which way the batch moved and the rate that decided it. Neither is stored
    // on a task row; both are logged, so a run that surprised someone can be
    // explained from the logs without re-deriving it.
    [property: JsonPropertyName("direction")] string Direction,
    [property: JsonPropertyName("completionRate")] double? CompletionRate,

    [property: JsonPropertyName("tasks")] IReadOnlyList<AdaptedTask> Tasks);

public sealed record AdaptedTask(
    [property: JsonPropertyName("templateId")] string TemplateId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("tag")] string Tag,
    [property: JsonPropertyName("dimension")] string? Dimension,

    // How much the task asks of someone, on the AI service's own scale. Stored
    // nowhere: the backend forwards history and stores titles, and what the
    // scale means is not something this side should start having opinions about.
    [property: JsonPropertyName("effort")] int Effort,

    // Days from the day the batch is applied; 0 is that day.
    [property: JsonPropertyName("dayOffset")] int DayOffset,

    // True when the user has had this task before, which a reinforcing batch is
    // supposed to produce. Carried so the screen can tell a repeat from
    // something new rather than guess.
    [property: JsonPropertyName("repeated")] bool Repeated);
