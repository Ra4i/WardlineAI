namespace WardlineAI.Api.Contracts.Safety;

// Absent means "leave alone", the same rule PATCH /preferences follows.
public sealed record UpdateSafeModeSettingsRequest(
    List<string>? TrustedContactIds,
    int? InactivityThresholdMinutes);
