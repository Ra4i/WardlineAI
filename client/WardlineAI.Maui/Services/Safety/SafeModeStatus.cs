namespace WardlineAI.Maui.Services.Safety;

public sealed class SafeModeStatus : IEquatable<SafeModeStatus>
{
    public bool IsActive { get; init; }
    public DateTimeOffset? ActivatedAt { get; init; }
    public int InactivityThresholdMinutes { get; init; }
    public int MinInactivityThresholdMinutes { get; init; }
    public DateTimeOffset? LastActivityAt { get; init; }
    public IReadOnlyList<string> TrustedContactIds { get; init; }

    // A one-time message from the server ("contacts_removed"), or null.
    public string? Notice { get; init; }

    public SafeModeStatus(bool isActive, DateTimeOffset? activatedAt, int inactivityThresholdMinutes, int minInactivityThresholdMinutes, DateTimeOffset? lastActivityAt, IReadOnlyList<string> trustedContactIds, string? notice = null)
    {
        IsActive = isActive;
        ActivatedAt = activatedAt;
        InactivityThresholdMinutes = inactivityThresholdMinutes;
        MinInactivityThresholdMinutes = minInactivityThresholdMinutes;
        LastActivityAt = lastActivityAt;
        TrustedContactIds = trustedContactIds;
        Notice = notice;
    }

    public bool Equals(SafeModeStatus? other) =>
        other is not null
        && EqualityComparer<bool>.Default.Equals(IsActive, other.IsActive)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(ActivatedAt, other.ActivatedAt)
        && EqualityComparer<int>.Default.Equals(InactivityThresholdMinutes, other.InactivityThresholdMinutes)
        && EqualityComparer<int>.Default.Equals(MinInactivityThresholdMinutes, other.MinInactivityThresholdMinutes)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(LastActivityAt, other.LastActivityAt)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(TrustedContactIds, other.TrustedContactIds)
        && EqualityComparer<string?>.Default.Equals(Notice, other.Notice);

    public override bool Equals(object? obj) => Equals(obj as SafeModeStatus);

    public override int GetHashCode() => HashCode.Combine(IsActive, ActivatedAt, InactivityThresholdMinutes, MinInactivityThresholdMinutes, LastActivityAt, TrustedContactIds, Notice);

    public override string ToString() =>
        $"SafeModeStatus {{ IsActive = {IsActive}, ActivatedAt = {ActivatedAt}, InactivityThresholdMinutes = {InactivityThresholdMinutes}, MinInactivityThresholdMinutes = {MinInactivityThresholdMinutes}, LastActivityAt = {LastActivityAt}, TrustedContactIds = {TrustedContactIds}, Notice = {Notice} }}";

    public static bool operator ==(SafeModeStatus? left, SafeModeStatus? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SafeModeStatus? left, SafeModeStatus? right) => !(left == right);
}
