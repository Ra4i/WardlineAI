using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.RiskAssessment;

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

    public static AssessmentAnswers FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? throw new InvalidOperationException("The assessment has no stored answers.")
            : JsonSerializer.Deserialize<AssessmentAnswers>(json, SerializerOptions)
              ?? throw new InvalidOperationException("The assessment's stored answers are unreadable.");
}

public sealed record StoredAnswer(
    [property: JsonPropertyName("questionId")] string QuestionId,

    [property: JsonPropertyName("dimension")] string Dimension,

    [property: JsonPropertyName("value")] int Value,

    [property: JsonPropertyName("label")] string Label);
