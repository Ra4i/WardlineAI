using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Preferences;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdatePreferencesRequest
{
    public bool? NotificationsEnabled { get; set; }

    public bool? SafeModeDefault { get; set; }

    public bool? AppLockEnabled { get; set; }

    public string? Language { get; set; }
}
