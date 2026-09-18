namespace WardlineAI.Api.Contracts.Session;

// The entire result of authenticating with WardlineAI. There is no profile, no
// email and no password: UserId is an opaque GUID, and SessionToken is a bearer
// token carrying only that id and its validity window.
public sealed class SessionResponse : IEquatable<SessionResponse>
{
    public string SessionToken { get; init; }
    public string UserId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }

    public SessionResponse(string sessionToken, string userId, DateTimeOffset expiresAt)
    {
        SessionToken = sessionToken;
        UserId = userId;
        ExpiresAt = expiresAt;
    }

    public bool Equals(SessionResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(SessionToken, other.SessionToken)
        && EqualityComparer<string>.Default.Equals(UserId, other.UserId)
        && EqualityComparer<DateTimeOffset>.Default.Equals(ExpiresAt, other.ExpiresAt);

    public override bool Equals(object? obj) => Equals(obj as SessionResponse);

    public override int GetHashCode() => HashCode.Combine(SessionToken, UserId, ExpiresAt);

    public override string ToString() => $"SessionResponse {{ SessionToken = {SessionToken}, UserId = {UserId}, ExpiresAt = {ExpiresAt} }}";

    public static bool operator ==(SessionResponse? left, SessionResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SessionResponse? left, SessionResponse? right) => !(left == right);
}
