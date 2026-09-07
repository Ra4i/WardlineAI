using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Diary;

// Mirrors the API's diary-insights contracts.

public sealed record DiaryInsights(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("insights")] IReadOnlyList<DiaryInsight> Insights,
    [property: JsonPropertyName("entryCount")] int EntryCount,

    // How many entries are needed before anything is claimed. Zero when nobody
    // has been asked yet — the AI service owns this number and the app does not
    // keep a copy, so "три записа още" is only said when the API has said it.
    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,

    [property: JsonPropertyName("generatedAt")] DateTimeOffset? GeneratedAt);

public sealed record DiaryInsight(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy);

// Whether there was enough diary to say anything at all.
//
// The distinction is the whole reason this screen can be honest. "We looked and
// found no pattern" and "there is not enough diary yet" are opposite messages to
// someone three days in, and the app says a different thing for each.
public static class DiaryInsightStatuses
{
    public const string Ok = "ok";
    public const string NotEnoughData = "not_enough_data";
}
