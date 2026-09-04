using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services;

// Mirrors WardlineAI.Api.Contracts.SessionResponse.
public sealed record SessionResponse(
    [property: JsonPropertyName("sessionToken")] string SessionToken,
    [property: JsonPropertyName("userId")] string UserId,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt);
