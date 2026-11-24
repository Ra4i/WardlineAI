namespace WardlineAI.Maui.Services.Profile;

public sealed class ProfileResponse : IEquatable<ProfileResponse>
{
    public string UserId { get; init; }
    public string? Mode { get; init; }

    // Whether the server has the parents' chat switched on. A server that does
    // not send the field is an older one, which has no such chat to hide.
    public bool PeerChatEnabled { get; init; }

    // How long the server keeps chat messages, for the notice's "after N days".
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
