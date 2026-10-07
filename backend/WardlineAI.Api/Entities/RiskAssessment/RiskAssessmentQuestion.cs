using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.RiskAssessment;

public class RiskAssessmentQuestion
{
    public Guid Id { get; set; }

    public RiskDimension Dimension { get; set; }

    public string Prompt { get; set; } = null!;

    public string Kind { get; set; } = QuestionKinds.Scale;

    public IReadOnlyList<QuestionOption> Options { get; set; } = [];

    public int DisplayOrder { get; set; }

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
