using System.Text.Json;

namespace WardlineAI.Api.Services.Gamification;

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
