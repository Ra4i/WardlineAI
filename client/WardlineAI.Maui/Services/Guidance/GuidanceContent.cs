using System.Text.Json;

namespace WardlineAI.Maui.Services.Guidance;

// The guidance text, read from a bundled JSON file (Resources/Raw) so the copy
// can be edited without touching code. Parse refuses a file that would draw a
// broken card rather than showing half of it.
public sealed class GuidanceContent
{
    public const string ParentFile = "parent-guidance.json";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public string? Intro { get; init; }

    public IReadOnlyList<GuidanceCard> Cards { get; init; } = [];

    public static GuidanceContent Parse(string json)
    {
        var content = JsonSerializer.Deserialize<GuidanceContent>(json, SerializerOptions)
            ?? throw new InvalidDataException("Guidance file is empty.");

        if (content.Cards.Count == 0)
        {
            throw new InvalidDataException("Guidance file has no cards.");
        }

        foreach (var card in content.Cards)
        {
            if (string.IsNullOrWhiteSpace(card.Title) || string.IsNullOrWhiteSpace(card.Body))
            {
                throw new InvalidDataException("Every guidance card needs a title and a body.");
            }

            if (string.IsNullOrWhiteSpace(card.ActionLabel) != string.IsNullOrWhiteSpace(card.ActionRoute))
            {
                throw new InvalidDataException($"Guidance card '{card.Title}' needs both actionLabel and actionRoute, or neither.");
            }

            if (card.ActionRoute is not null && !AppRoutes.IsKnown(card.ActionRoute))
            {
                throw new InvalidDataException($"Guidance card '{card.Title}' points at unknown route '{card.ActionRoute}'.");
            }
        }

        return content;
    }
}
