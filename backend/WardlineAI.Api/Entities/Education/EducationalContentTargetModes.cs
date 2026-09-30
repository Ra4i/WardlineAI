using System.Text.Json;

namespace WardlineAI.Api.Entities.Education;

public static class EducationalContentTargetModes
{
    public static string ToJson(IReadOnlyList<string> modes) => JsonSerializer.Serialize(modes);

    public static IReadOnlyList<string> FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<string>>(json) ?? [];
}
