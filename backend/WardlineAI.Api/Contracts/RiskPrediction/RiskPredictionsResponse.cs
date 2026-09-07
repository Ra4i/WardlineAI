using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.RiskPrediction;

// What GET /risk-predictions returns.
//
// Always a 200, never a 404 — the same arrangement as DiaryInsightsResponse
// and for the same reason: a person with no forecast yet has not asked for
// something that does not exist, they have a diary too short to forecast
// from, which is where everyone starts.
public sealed record RiskPredictionsResponse(
    // "ok" or "not_enough_data" — see RiskPredictionStatuses.
    [property: JsonPropertyName("status")] string Status,

    // The forecasts, newest reading, strongest first. Legitimately empty on
    // an "ok" status: a bundle with no correlation in it is the ordinary
    // case, and filling the space with an invented one is the one thing this
    // feature must never do.
    [property: JsonPropertyName("predictions")] IReadOnlyList<RiskPredictionResponse> Predictions,

    // How many diary entries the forecast was drawn from, and how many are
    // needed. Both come from the AI service, so the screen can say how much
    // more is needed without this backend holding a second copy of a number
    // it does not decide.
    [property: JsonPropertyName("entryCount")] int EntryCount,
    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,

    // When the forecast was taken, or null if none ever has been.
    [property: JsonPropertyName("generatedAt")] DateTimeOffset? GeneratedAt);

public sealed record RiskPredictionResponse(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy);
