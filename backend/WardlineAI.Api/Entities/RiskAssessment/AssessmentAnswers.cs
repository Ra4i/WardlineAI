using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.RiskAssessment;

// The documented shape of risk_assessments.answers — the contract between this
// API and TASK-011's scoring in the Python AI service.
//
// Every answer carries its own dimension rather than being grouped under one,
// and carries it as a flat string. The scoring service can therefore read a row
// without joining back to the question bank, and without knowing anything about
// how the questionnaire was worded or ordered when it was taken. That matters
// because the bank is editable data: a question reworded or retired next month
// must not change how a row stored today scores.
//
// SchemaVersion is what makes that safe to rely on. If this shape ever changes,
// it goes up and the scoring service can branch on it instead of guessing from
// the presence of a key.
public sealed record AssessmentAnswers
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    [JsonPropertyName("answers")]
    public IReadOnlyList<StoredAnswer> Answers { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    // Unlike UserPreferences.FromJson there is no safe default to fall back on:
    // an unreadable set of answers is a broken assessment, and quietly turning
    // it into an empty one would hand the scoring service a row that looks like
    // a completed questionnaire nobody answered.
    public static AssessmentAnswers FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? throw new InvalidOperationException("The assessment has no stored answers.")
            : JsonSerializer.Deserialize<AssessmentAnswers>(json, SerializerOptions)
              ?? throw new InvalidOperationException("The assessment's stored answers are unreadable.");
}

public sealed record StoredAnswer(
    // Which question was asked. Kept even though the dimension and label are
    // stored alongside, so an answer can still be traced to its source row.
    [property: JsonPropertyName("questionId")] string QuestionId,

    // The reason this record exists — see the note above.
    [property: JsonPropertyName("dimension")] string Dimension,

    [property: JsonPropertyName("value")] int Value,

    // What the user actually read and picked, frozen at submission time.
    [property: JsonPropertyName("label")] string Label);
