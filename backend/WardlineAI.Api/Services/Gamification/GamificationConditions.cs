using System.Text.Json;

namespace WardlineAI.Api.Services.Gamification;

// Reads a badge's condition — the one documented shape every row in
// badges.conditions is written in: a single count name and the threshold it
// must reach, e.g. {"journal_entries_count":1}. TASK-002 seeded five badges
// in this shape; a badge added later that needs a kind of count this class
// does not know is simply never awarded, which GamificationService treats as
// "not yet met" rather than a startup failure — a malformed or
// forward-looking condition must not take badge evaluation down for every
// other badge.
public static class GamificationConditions
{
    public static bool TryParse(string? conditions, out string countName, out int threshold)
    {
        countName = string.Empty;
        threshold = 0;

        if (string.IsNullOrWhiteSpace(conditions))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(conditions);

            var property = document.RootElement.EnumerateObject().FirstOrDefault();

            if (property.Value.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            countName = property.Name;
            threshold = property.Value.GetInt32();

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
