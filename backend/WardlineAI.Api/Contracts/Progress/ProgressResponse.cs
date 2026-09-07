using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Progress;

// What GET /progress returns: the caller's own snapshots inside the requested
// window, oldest first.
//
// Sparse, deliberately. A day with no snapshot row is not sent as a row full of
// nulls — it is simply absent, which is what ProgressRollupService's own
// "nothing to roll up" decision already means: the app had no signal for that
// user on that day at all. The chart is expected to read a missing date as a
// gap rather than as a flat zero; padding every day in would make every gap
// look like a network response the client forgot to fill in, when it is
// instead the truest thing this endpoint can say about that day.
public sealed record ProgressResponse(
    // "7d", "30d" or "90d" — echoed back rather than re-derived, so the client
    // can label the chart from the same value it asked for.
    [property: JsonPropertyName("range")] string Range,

    [property: JsonPropertyName("snapshots")] IReadOnlyList<ProgressSnapshotResponse> Snapshots);

public sealed record ProgressSnapshotResponse(
    [property: JsonPropertyName("date")] DateOnly Date,

    // Each nullable on its own: a day rolled up from a diary entry but no due
    // task has real mood/craving/usedToday values and null task figures, or the
    // other way round. See ProgressSnapshot for what makes each one null.
    [property: JsonPropertyName("mood")] int? Mood,
    [property: JsonPropertyName("craving")] int? Craving,
    [property: JsonPropertyName("usedToday")] bool? UsedToday,
    [property: JsonPropertyName("tasksCompleted")] int? TasksCompleted,
    [property: JsonPropertyName("tasksTotal")] int? TasksTotal,
    [property: JsonPropertyName("sleepHours")] double? SleepHours,
    [property: JsonPropertyName("activityMinutes")] int? ActivityMinutes);
