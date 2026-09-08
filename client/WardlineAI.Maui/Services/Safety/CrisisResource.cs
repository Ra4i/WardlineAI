using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Safety;

public sealed record CrisisResource(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("phoneNumber")] string? PhoneNumber,
    [property: JsonPropertyName("url")] string? Url,
    [property: JsonPropertyName("region")] string? Region);
