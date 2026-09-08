using System.Text.Json;

namespace WardlineAI.Api.Entities.Education;

// Which of the app's modes a piece of content is meant for, e.g.
// ["problem", "parent"] — the same wire spelling UserModes uses, so a mode
// stored here and a user's own mode can be compared directly with no
// translation. An empty list means unrestricted: content nobody has
// targeted is content everybody sees, not content nobody does.
public static class EducationalContentTargetModes
{
    public static string ToJson(IReadOnlyList<string> modes) => JsonSerializer.Serialize(modes);

    public static IReadOnlyList<string> FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<string>>(json) ?? [];
}
