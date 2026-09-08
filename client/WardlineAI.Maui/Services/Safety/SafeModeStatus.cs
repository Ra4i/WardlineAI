using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Safety;

// Mirrors the API's SafeModeStatusResponse.
public sealed record SafeModeStatus(
    [property: JsonPropertyName("isActive")] bool IsActive,
    [property: JsonPropertyName("activatedAt")] DateTimeOffset? ActivatedAt,
    [property: JsonPropertyName("inactivityThresholdMinutes")] int InactivityThresholdMinutes,
    [property: JsonPropertyName("lastActivityAt")] DateTimeOffset? LastActivityAt,
    [property: JsonPropertyName("trustedContactIds")] IReadOnlyList<string> TrustedContactIds);
