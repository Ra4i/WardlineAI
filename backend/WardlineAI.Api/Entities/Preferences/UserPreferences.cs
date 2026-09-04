using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities.Preferences;

// The full, documented shape of users.preferences. Stored as jsonb but never
// handled as arbitrary JSON: this record is the only thing that is ever written
// to the column, so a later feature reading a preference gets a value it can
// rely on rather than whatever a client happened to send.
//
// Adding a preference means adding a property here with a default, so rows
// written before it existed keep deserialising.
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

    // Property names are pinned with attributes, so storage and the wire agree
    // regardless of whatever naming policy MVC is configured with.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    // A row written before a preference existed simply lacks that key and picks
    // up the property default. A row that is somehow unreadable falls back to
    // the defaults rather than failing the request: settings are not worth a
    // 500, and the next write repairs the row.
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
