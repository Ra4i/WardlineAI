using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Admin;

// What the admin page sends. Every field is nullable so that a missing one is a
// validation error with a message, rather than a 400 from the model binder with
// nothing useful in it. Note what is absent: there is no role here and no role
// anywhere else a request can reach, which is the whole reason admin creation
// lives in a command on the server.
//
// Unknown top-level fields are an error, not something ignored: a request that
// tries to send a "role" is refused outright rather than quietly accepted
// minus the field.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminEducationRequest
{
    public string? Title { get; init; }

    public string? Slug { get; init; }

    public string? ContentType { get; init; }

    public JsonElement Body { get; init; }

    public IReadOnlyList<string>? TargetModes { get; init; }

    public string? Category { get; init; }

    public int? DisplayOrder { get; init; }

    public bool? IsPublished { get; init; }
}

// More than the public response carries: an admin needs to see the unpublished
// flag, the ordering and the timestamps, which GET /education never exposes.
public sealed record AdminEducationResponse(
    string ContentId,
    string Title,
    string? Slug,
    string ContentType,
    JsonElement Body,
    IReadOnlyList<string> TargetModes,
    string? Category,
    int DisplayOrder,
    bool IsPublished,
    bool IsReadOnly,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
