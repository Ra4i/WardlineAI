using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Progress;

// Mirrors the API's progress contracts — see the backend's ProgressResponse.
//
// Every metric is nullable, and deliberately so: a day the nightly rollup had
// no signal for is a day these are null, never a fabricated zero. A day with
// no row at all is not represented here either — GET /progress only sends
// back the days it actually rolled up, so a gap in the list IS the gap.
public sealed record ProgressSnapshot(
    [property: JsonPropertyName("date")] DateOnly Date,
    [property: JsonPropertyName("mood")] int? Mood,
    [property: JsonPropertyName("craving")] int? Craving,
    [property: JsonPropertyName("usedToday")] bool? UsedToday,
    [property: JsonPropertyName("tasksCompleted")] int? TasksCompleted,
    [property: JsonPropertyName("tasksTotal")] int? TasksTotal,
    [property: JsonPropertyName("sleepHours")] double? SleepHours,
    [property: JsonPropertyName("activityMinutes")] int? ActivityMinutes);

public sealed record ProgressResponse(
    [property: JsonPropertyName("range")] string Range,
    [property: JsonPropertyName("snapshots")] IReadOnlyList<ProgressSnapshot> Snapshots);
