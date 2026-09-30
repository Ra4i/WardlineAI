using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.Preferences;

public sealed record UserPreferences
{
    [JsonPropertyName("notificationsEnabled")]
    public bool NotificationsEnabled { get; init; } = true;

    [JsonPropertyName("safeModeDefault")]
    public bool SafeModeDefault { get; init; }

    [JsonPropertyName("appLockEnabled")]
    public bool AppLockEnabled { get; init; }

    [JsonPropertyName("language")]
    public string Language { get; init; } = Languages.Bulgarian;

    public static UserPreferences Default { get; } = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    public static UserPreferences FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Default;
        }

        try
        {
            return JsonSerializer.Deserialize<UserPreferences>(json, SerializerOptions) ?? Default;
        }
        catch (JsonException)
        {
            return Default;
        }
    }
}

public static class Languages
{
    public const string Bulgarian = "bg";
    public const string English = "en";

    public static IReadOnlyList<string> All { get; } = [Bulgarian, English];

    public static bool IsSupported(string? language) => language is not null && All.Contains(language);
}
