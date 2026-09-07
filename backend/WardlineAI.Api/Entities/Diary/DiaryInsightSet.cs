using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.Diary;

// The statements the AI service produced, stored as a jsonb array.
//
// Same arrangement as DiaryTags and UserPreferences: a typed record on the way
// in, jsonb on the way out, with a ValueComparer in the DbContext so EF notices
// a change. Typed rather than a raw string because a screen renders these
// straight to a person, and "whatever the AI service sent" is not a shape a
// renderer can rely on.
public sealed record DiaryInsightSet
{
    // A ceiling, not a target. The AI service returns at most three today; this
    // is here so a change over there cannot turn one analysis into an unbounded
    // row, and it truncates rather than refuses — a reading with three of five
    // statements is still worth showing.
    public const int MaxInsights = 10;

    public static DiaryInsightSet Empty { get; } = new();

    [JsonPropertyName("insights")]
    public IReadOnlyList<DiaryInsight> Insights { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    // Drops anything unusable and keeps the first MaxInsights.
    //
    // A statement with no words in it, or with nothing to do about it, is
    // dropped rather than stored: an observation about someone's worst days
    // handed over with no strategy is a burden, and a blank line on the screen
    // is worse than one fewer insight.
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

    // An unreadable value falls back to empty rather than failing the request —
    // the same trade DiaryTags and UserPreferences make. Insights are the most
    // disposable thing this app stores: the next analysis replaces them, and a
    // diary screen that cannot show a pattern is still a diary screen.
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

    // Value equality over the list rather than the reference, which is what lets
    // EF's ValueComparer notice a change — see DiaryTags for the same note.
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

// One thing the AI service noticed, and one thing to try about it.
//
// The strategy is not optional, here or over there: this app does not tell
// someone a hard fact about their own weeks and then leave them holding it.
public sealed record DiaryInsight(
    // Which detector produced this — a weekday craving spike, a recurring
    // trigger, a mood trend, something that has been helping. Carried so the
    // screen can group or single out a kind later without parsing the sentence,
    // and so a surprising statement can be traced to the rule behind it.
    [property: JsonPropertyName("kind")] string Kind,

    // The plain-language sentence, in Bulgarian, written by the AI service. This
    // backend never writes one and never edits one.
    [property: JsonPropertyName("statement")] string Statement,

    // What to try about it.
    [property: JsonPropertyName("strategy")] string Strategy);
