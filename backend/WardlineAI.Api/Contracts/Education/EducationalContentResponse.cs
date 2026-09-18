using System.Text.Json;

namespace WardlineAI.Api.Contracts.Education;

// One item in the content library, as the browsing screen renders it. Body
// is passed through as a JsonElement rather than deserialised into a C#
// shape — its structure depends on ContentType, and the client already has
// to switch on that to pick a viewer, so this API does not force a second,
// server-side switch onto a shape that would only be discarded again.
public sealed class EducationalContentResponse : IEquatable<EducationalContentResponse>
{
    public string ContentId { get; init; }
    public string Title { get; init; }
    public string? Slug { get; init; }
    public string ContentType { get; init; }
    public JsonElement Body { get; init; }
    public string? Category { get; init; }

    public EducationalContentResponse(
        string contentId,
        string title,
        string? slug,
        string contentType,
        JsonElement body,
        string? category)
    {
        ContentId = contentId;
        Title = title;
        Slug = slug;
        ContentType = contentType;
        Body = body;
        Category = category;
    }

    public bool Equals(EducationalContentResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(ContentId, other.ContentId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string?>.Default.Equals(Slug, other.Slug)
        && EqualityComparer<string>.Default.Equals(ContentType, other.ContentType)
        && EqualityComparer<JsonElement>.Default.Equals(Body, other.Body)
        && EqualityComparer<string?>.Default.Equals(Category, other.Category);

    public override bool Equals(object? obj) => Equals(obj as EducationalContentResponse);

    public override int GetHashCode() => HashCode.Combine(ContentId, Title, Slug, ContentType, Body, Category);

    public override string ToString() =>
        $"EducationalContentResponse {{ ContentId = {ContentId}, Title = {Title}, Slug = {Slug}, "
        + $"ContentType = {ContentType}, Body = {Body}, Category = {Category} }}";

    public static bool operator ==(EducationalContentResponse? left, EducationalContentResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(EducationalContentResponse? left, EducationalContentResponse? right) => !(left == right);
}
