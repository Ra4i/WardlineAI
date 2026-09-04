using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Profile;

// Mirrors WardlineAI.Api.Contracts.ProfileResponse. Mode is null until the user
// picks one.
public sealed record ProfileResponse(
    [property: JsonPropertyName("userId")] string UserId,
    [property: JsonPropertyName("mode")] string? Mode);
