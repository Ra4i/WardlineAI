using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.RiskPrediction;

// Mirrors the API's risk-predictions contracts.

public sealed record RiskPredictions(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("predictions")] IReadOnlyList<RiskPredictionItem> Predictions,
    [property: JsonPropertyName("entryCount")] int EntryCount,
    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,
    [property: JsonPropertyName("generatedAt")] DateTimeOffset? GeneratedAt);

public sealed record RiskPredictionItem(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy);

// Whether there was enough diary to forecast from at all — the same
// distinction DiaryInsightStatuses draws, and for the same reason: "we looked
// and found no pattern" and "there is not enough diary yet" are opposite
// messages to someone three days in.
public static class RiskPredictionStatuses
{
    public const string Ok = "ok";
    public const string NotEnoughData = "not_enough_data";
}
