using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.Diary;

public sealed record DiaryInsightSet
{
    public const int MaxInsights = 10;

    public static DiaryInsightSet Empty { get; } = new();

    [JsonPropertyName("insights")]
    public IReadOnlyList<DiaryInsight> Insights { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static DiaryInsightSet From(IEnumerable<DiaryInsight?>? insights)
    {
        if (insights is null)
        {
            return Empty;
        }

        var kept = new List<DiaryInsight>();

        foreach (var insight in insights)
        {
            if (insight is null
                || string.IsNullOrWhiteSpace(insight.Statement)
                || string.IsNullOrWhiteSpace(insight.Strategy))
            {
                continue;
            }

            kept.Add(insight);

            if (kept.Count == MaxInsights)
            {
                break;
            }
        }

        return new DiaryInsightSet { Insights = kept };
    }

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    public static DiaryInsightSet FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            return JsonSerializer.Deserialize<DiaryInsightSet>(json, SerializerOptions) ?? Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public bool Equals(DiaryInsightSet? other) =>
        other is not null && Insights.SequenceEqual(other.Insights);

    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var insight in Insights)
        {
            hash.Add(insight);
        }

        return hash.ToHashCode();
    }
}

public sealed record DiaryInsight(
    [property: JsonPropertyName("kind")] string Kind,

    [property: JsonPropertyName("statement")] string Statement,

    [property: JsonPropertyName("strategy")] string Strategy);
