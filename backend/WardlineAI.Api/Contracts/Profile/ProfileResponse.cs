namespace WardlineAI.Api.Contracts.Profile;

// Everything WardlineAI knows about a user: an opaque id and which of the three
// journeys they chose. Mode is null until they pick one.
public sealed class ProfileResponse : IEquatable<ProfileResponse>
{
    public string UserId { get; init; }
    public string? Mode { get; init; }

    public ProfileResponse(string userId, string? mode)
    {
        UserId = userId;
        Mode = mode;
    }

    public bool Equals(ProfileResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(UserId, other.UserId)
        && EqualityComparer<string?>.Default.Equals(Mode, other.Mode);

    public override bool Equals(object? obj) => Equals(obj as ProfileResponse);

    public override int GetHashCode() => HashCode.Combine(UserId, Mode);

    public override string ToString() => $"ProfileResponse {{ UserId = {UserId}, Mode = {Mode} }}";

    public static bool operator ==(ProfileResponse? left, ProfileResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProfileResponse? left, ProfileResponse? right) => !(left == right);
}
