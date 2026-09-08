namespace WardlineAI.Api.Contracts.Gamification;

public sealed record BadgeResponse(
    string Code,
    string Name,
    string? Description,
    string? IconUrl,
    DateTimeOffset AwardedAt);
