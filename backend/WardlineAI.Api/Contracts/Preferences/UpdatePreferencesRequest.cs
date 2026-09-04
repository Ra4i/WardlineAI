using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Preferences;

// A partial update: every property is nullable, and only the ones present in
// the body are applied. That is what makes PATCH meaningful — a client toggling
// one switch does not have to echo back the other three and risk clobbering a
// change made on another device.
//
// Disallow is what rejects unknown keys: System.Text.Json throws on a property
// this type does not declare, MVC turns that into a model-state error, and the
// standard 400 comes back. A misspelled key is a bug worth surfacing, not
// something to silently drop.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdatePreferencesRequest
{
    [JsonPropertyName("notificationsEnabled")]
    public bool? NotificationsEnabled { get; set; }

    [JsonPropertyName("safeModeDefault")]
    public bool? SafeModeDefault { get; set; }

    [JsonPropertyName("appLockEnabled")]
    public bool? AppLockEnabled { get; set; }

    [JsonPropertyName("language")]
    public string? Language { get; set; }
}
