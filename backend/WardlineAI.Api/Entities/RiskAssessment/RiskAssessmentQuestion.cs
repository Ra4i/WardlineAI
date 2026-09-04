using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.RiskAssessment;

// One question in the risk questionnaire.
//
// The bank is DATA, not C#: these are rows, so the question set can be reworded,
// reordered, retired or extended with a SQL statement and no redeploy of either
// the API or the client. The client renders whatever GET
// /risk-assessment/questions hands it and knows nothing about the wording.
public class RiskAssessmentQuestion
{
    public Guid Id { get; set; }

    // What this question measures. Stored as its wire spelling and pinned by a
    // CHECK constraint, so a question cannot enter the bank tagged with a
    // dimension the scoring service has never heard of.
    public RiskDimension Dimension { get; set; }

    public string Prompt { get; set; } = null!;

    // "scale" or "choice" — a presentation hint. Both are answered by picking
    // one option; the difference is that a scale's options are ordered from
    // least to most concerning and a choice's are not.
    public string Kind { get; set; } = QuestionKinds.Scale;

    // JSONB. The answers a user may pick, each with the value stored for it.
    public IReadOnlyList<QuestionOption> Options { get; set; } = [];

    // Ascending. Ties broken by id so the order is total and a client paging
    // through the questionnaire cannot see two different sequences.
    public int DisplayOrder { get; set; }

    // Retiring a question means clearing this, never deleting the row: answers
    // already stored reference it by id.
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public static class QuestionKinds
{
    public const string Scale = "scale";
    public const string Choice = "choice";

    public static IReadOnlyList<string> All { get; } = [Scale, Choice];

    public static bool IsSupported(string? kind) => kind is not null && All.Contains(kind);
}

// One selectable answer. Value is what gets stored and scored; Label is what the
// user reads and is carried into the stored answer too, so a later reader of a
// risk_assessments row can see what was actually asked and picked even after the
// bank has been reworded.
public sealed record QuestionOption(
    [property: JsonPropertyName("value")] int Value,
    [property: JsonPropertyName("label")] string Label);

public static class QuestionOptions
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string ToJson(IReadOnlyList<QuestionOption> options) =>
        JsonSerializer.Serialize(options, SerializerOptions);

    // A row whose options are unreadable is a broken question, and serving a
    // question with no answers is worse than serving none: the caller filters
    // these out rather than showing a dead end.
    public static IReadOnlyList<QuestionOption> FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<QuestionOption>>(json, SerializerOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
