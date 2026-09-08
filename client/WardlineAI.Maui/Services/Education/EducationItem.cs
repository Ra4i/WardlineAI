using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Education;

// Mirrors the API's EducationalContentResponse. Body is left as JsonElement
// rather than deserialised into one shape: which shape it is depends on
// ContentType, and each viewer reads only the shape it needs — the same
// reasoning the backend gives for not typing it either.
public sealed record EducationItem(
    [property: JsonPropertyName("contentId")] string ContentId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("body")] JsonElement Body,
    [property: JsonPropertyName("category")] string? Category);
