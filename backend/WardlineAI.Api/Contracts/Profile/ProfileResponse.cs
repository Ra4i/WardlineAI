namespace WardlineAI.Api.Contracts.Profile;

public sealed class ProfileResponse : IEquatable<ProfileResponse>
{
    public string UserId { get; init; }
    public string? Mode { get; init; }

    // Whether the parents' chat is switched on for this server
    // (PeerChat:Enabled). The app reads it to decide whether to show the card;
    // the endpoints themselves answer 404 when it is off.
    public bool PeerChatEnabled { get; init; }

    // PeerChat:RetentionDays, so the notice the app shows before the first
    // visit can state the real number instead of a copy of it.
    public int PeerChatRetentionDays { get; init; }

    public ProfileResponse(
        string userId, string? mode, bool peerChatEnabled = true, int peerChatRetentionDays = 14)
    {
        UserId = userId;
        Mode = mode;
        PeerChatEnabled = peerChatEnabled;
        PeerChatRetentionDays = peerChatRetentionDays;
    }

    public bool Equals(ProfileResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(UserId, other.UserId)
        && EqualityComparer<string?>.Default.Equals(Mode, other.Mode)
        && PeerChatEnabled == other.PeerChatEnabled
        && PeerChatRetentionDays == other.PeerChatRetentionDays;

    public override bool Equals(object? obj) => Equals(obj as ProfileResponse);

    public override int GetHashCode() => HashCode.Combine(UserId, Mode, PeerChatEnabled, PeerChatRetentionDays);

    public override string ToString() =>
        $"ProfileResponse {{ UserId = {UserId}, Mode = {Mode}, PeerChatEnabled = {PeerChatEnabled}, PeerChatRetentionDays = {PeerChatRetentionDays} }}";

    public static bool operator ==(ProfileResponse? left, ProfileResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProfileResponse? left, ProfileResponse? right) => !(left == right);
}
