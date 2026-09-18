namespace WardlineAI.Maui.Services.Gamification;

public sealed class BadgeAward : IEquatable<BadgeAward>
{
    public string Code { get; init; }
    public string Name { get; init; }
    public string? Description { get; init; }
    public string? IconUrl { get; init; }
    public DateTimeOffset AwardedAt { get; init; }

    public BadgeAward(string code, string name, string? description, string? iconUrl, DateTimeOffset awardedAt)
    {
        Code = code;
        Name = name;
        Description = description;
        IconUrl = iconUrl;
        AwardedAt = awardedAt;
    }

    public bool Equals(BadgeAward? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Code, other.Code)
        && EqualityComparer<string>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<string?>.Default.Equals(IconUrl, other.IconUrl)
        && EqualityComparer<DateTimeOffset>.Default.Equals(AwardedAt, other.AwardedAt);

    public override bool Equals(object? obj) => Equals(obj as BadgeAward);

    public override int GetHashCode() => HashCode.Combine(Code, Name, Description, IconUrl, AwardedAt);

    public override string ToString() =>
        $"BadgeAward {{ Code = {Code}, Name = {Name}, Description = {Description}, IconUrl = {IconUrl}, AwardedAt = {AwardedAt} }}";

    public static bool operator ==(BadgeAward? left, BadgeAward? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(BadgeAward? left, BadgeAward? right) => !(left == right);
}
