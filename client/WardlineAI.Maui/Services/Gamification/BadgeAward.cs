using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Gamification;

public sealed record BadgeAward(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("iconUrl")] string? IconUrl,
    [property: JsonPropertyName("awardedAt")] DateTimeOffset AwardedAt);
