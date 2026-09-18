namespace WardlineAI.Api.Contracts.Gamification;

public sealed class BadgeResponse : IEquatable<BadgeResponse>
{
    public string Code { get; init; }
    public string Name { get; init; }
    public string? Description { get; init; }
    public string? IconUrl { get; init; }
    public DateTimeOffset AwardedAt { get; init; }

    public BadgeResponse(string code, string name, string? description, string? iconUrl, DateTimeOffset awardedAt)
    {
        Code = code;
        Name = name;
        Description = description;
        IconUrl = iconUrl;
        AwardedAt = awardedAt;
    }

    public bool Equals(BadgeResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Code, other.Code)
        && EqualityComparer<string>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<string?>.Default.Equals(IconUrl, other.IconUrl)
        && EqualityComparer<DateTimeOffset>.Default.Equals(AwardedAt, other.AwardedAt);

    public override bool Equals(object? obj) => Equals(obj as BadgeResponse);

    public override int GetHashCode() => HashCode.Combine(Code, Name, Description, IconUrl, AwardedAt);

    public override string ToString() =>
        $"BadgeResponse {{ Code = {Code}, Name = {Name}, Description = {Description}, IconUrl = {IconUrl}, AwardedAt = {AwardedAt} }}";

    public static bool operator ==(BadgeResponse? left, BadgeResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(BadgeResponse? left, BadgeResponse? right) => !(left == right);
}
