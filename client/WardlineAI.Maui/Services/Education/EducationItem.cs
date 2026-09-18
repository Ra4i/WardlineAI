using System.Text.Json;

namespace WardlineAI.Maui.Services.Education;

// Mirrors the API's EducationalContentResponse. Body is left as JsonElement
// rather than deserialised into one shape: which shape it is depends on
// ContentType, and each viewer reads only the shape it needs — the same
// reasoning the backend gives for not typing it either.
public sealed class EducationItem : IEquatable<EducationItem>
{
    public string ContentId { get; init; }
    public string Title { get; init; }
    public string? Slug { get; init; }
    public string ContentType { get; init; }
    public JsonElement Body { get; init; }
    public string? Category { get; init; }

    public EducationItem(string contentId, string title, string? slug, string contentType, JsonElement body, string? category)
    {
        ContentId = contentId;
        Title = title;
        Slug = slug;
        ContentType = contentType;
        Body = body;
        Category = category;
    }

    public bool Equals(EducationItem? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(ContentId, other.ContentId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string?>.Default.Equals(Slug, other.Slug)
        && EqualityComparer<string>.Default.Equals(ContentType, other.ContentType)
        && EqualityComparer<JsonElement>.Default.Equals(Body, other.Body)
        && EqualityComparer<string?>.Default.Equals(Category, other.Category);

    public override bool Equals(object? obj) => Equals(obj as EducationItem);

    public override int GetHashCode() => HashCode.Combine(ContentId, Title, Slug, ContentType, Body, Category);

    public override string ToString() =>
        $"EducationItem {{ ContentId = {ContentId}, Title = {Title}, Slug = {Slug}, ContentType = {ContentType}, Body = {Body}, Category = {Category} }}";

    public static bool operator ==(EducationItem? left, EducationItem? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(EducationItem? left, EducationItem? right) => !(left == right);
}
