using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.RiskPrediction;

// The forecasts the AI service produced, stored as a jsonb array.
//
// Same arrangement as DiaryInsightSet: a typed record on the way in, jsonb on
// the way out, with a ValueComparer in the DbContext so EF notices a change.
public sealed record RiskPredictionSet
{
    // A ceiling, not a target — the AI service returns at most three today.
    // Truncates rather than refuses, the same as DiaryInsightSet.MaxInsights.
    public const int MaxPredictions = 10;

    public static RiskPredictionSet Empty { get; } = new();

    [JsonPropertyName("predictions")]
    public IReadOnlyList<RiskPredictionItem> Predictions { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    // Drops anything unusable and keeps the first MaxPredictions — a forecast
    // with no strategy is a burden rather than a prediction, the same rule
    // DiaryInsightSet.From applies.
    public static RiskPredictionSet From(IEnumerable<RiskPredictionItem?>? predictions)
    {
        if (predictions is null)
        {
            return Empty;
        }

        var kept = new List<RiskPredictionItem>();

        foreach (var prediction in predictions)
        {
            if (prediction is null
                || string.IsNullOrWhiteSpace(prediction.Statement)
                || string.IsNullOrWhiteSpace(prediction.Strategy))
            {
                continue;
            }

            kept.Add(prediction);

            if (kept.Count == MaxPredictions)
            {
                break;
            }
        }

        return new RiskPredictionSet { Predictions = kept };
    }

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    // An unreadable value falls back to empty rather than failing the
    // request — the next forecast replaces it regardless.
    public static RiskPredictionSet FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            return JsonSerializer.Deserialize<RiskPredictionSet>(json, SerializerOptions) ?? Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public bool Equals(RiskPredictionSet? other) =>
        other is not null && Predictions.SequenceEqual(other.Predictions);

    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var prediction in Predictions)
        {
            hash.Add(prediction);
        }

        return hash.ToHashCode();
    }
}

// One forecast the AI service made, and one thing to try about it.
//
// The strategy is not optional, here or over there: this app does not tell
// someone a forecast about their own days and then leave them holding it.
public sealed record RiskPredictionItem(
    // Which detector produced this — a weekday spike, a trigger or emotion
    // correlation, a completion correlation. Carried so the screen can trace
    // a surprising forecast back to the rule behind it.
    [property: JsonPropertyName("kind")] string Kind,

    // The plain-language, forward-looking sentence, in Bulgarian, written by
    // the AI service. This backend never writes one and never edits one.
    [property: JsonPropertyName("statement")] string Statement,

    // What to try before it comes true.
    [property: JsonPropertyName("strategy")] string Strategy);
