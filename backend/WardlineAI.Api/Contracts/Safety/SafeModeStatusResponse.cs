namespace WardlineAI.Api.Contracts.Safety;

public sealed record SafeModeStatusResponse(
    bool IsActive,
    DateTimeOffset? ActivatedAt,
    int InactivityThresholdMinutes,
    DateTimeOffset? LastActivityAt,
    IReadOnlyList<string> TrustedContactIds);
