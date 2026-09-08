using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Education;

// One item in the content library, as the browsing screen renders it. Body
// is passed through as a JsonElement rather than deserialised into a C#
// shape — its structure depends on ContentType, and the client already has
// to switch on that to pick a viewer, so this API does not force a second,
// server-side switch onto a shape that would only be discarded again.
public sealed record EducationalContentResponse(
    [property: JsonPropertyName("contentId")] string ContentId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("body")] JsonElement Body,
    [property: JsonPropertyName("category")] string? Category);
