using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Preferences;

// A partial update. Null means "not part of this change" and is left out of the
// request body entirely, so toggling one switch cannot clobber a preference
// changed elsewhere.
public sealed class PreferencesUpdate
{
    [JsonPropertyName("notificationsEnabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? NotificationsEnabled { get; set; }

    [JsonPropertyName("safeModeDefault")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SafeModeDefault { get; set; }

    [JsonPropertyName("appLockEnabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AppLockEnabled { get; set; }

    [JsonPropertyName("language")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Language { get; set; }
}
