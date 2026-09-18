using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Preferences;

// A partial update. Null means "not part of this change" and is left out of the
// request body entirely, so toggling one switch cannot clobber a preference
// changed elsewhere.
public sealed class PreferencesUpdate
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? NotificationsEnabled { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SafeModeDefault { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AppLockEnabled { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Language { get; set; }
}
