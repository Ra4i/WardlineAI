namespace WardlineAI.Api.Contracts.Safety;

public sealed class SafeModeStatusResponse : IEquatable<SafeModeStatusResponse>
{
    public bool IsActive { get; init; }
    public DateTimeOffset? ActivatedAt { get; init; }
    public int InactivityThresholdMinutes { get; init; }
    public int MinInactivityThresholdMinutes { get; init; }
    public DateTimeOffset? LastActivityAt { get; init; }
    public IReadOnlyList<string> TrustedContactIds { get; init; }

    public SafeModeStatusResponse(
        bool isActive,
        DateTimeOffset? activatedAt,
        int inactivityThresholdMinutes,
        int minInactivityThresholdMinutes,
        DateTimeOffset? lastActivityAt,
        IReadOnlyList<string> trustedContactIds)
    {
        IsActive = isActive;
        ActivatedAt = activatedAt;
        InactivityThresholdMinutes = inactivityThresholdMinutes;
        MinInactivityThresholdMinutes = minInactivityThresholdMinutes;
        LastActivityAt = lastActivityAt;
        TrustedContactIds = trustedContactIds;
    }

    public bool Equals(SafeModeStatusResponse? other) =>
        other is not null
        && EqualityComparer<bool>.Default.Equals(IsActive, other.IsActive)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(ActivatedAt, other.ActivatedAt)
        && EqualityComparer<int>.Default.Equals(InactivityThresholdMinutes, other.InactivityThresholdMinutes)
        && EqualityComparer<int>.Default.Equals(MinInactivityThresholdMinutes, other.MinInactivityThresholdMinutes)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(LastActivityAt, other.LastActivityAt)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(TrustedContactIds, other.TrustedContactIds);

    public override bool Equals(object? obj) => Equals(obj as SafeModeStatusResponse);

    public override int GetHashCode() =>
        HashCode.Combine(IsActive, ActivatedAt, InactivityThresholdMinutes, MinInactivityThresholdMinutes, LastActivityAt, TrustedContactIds);

    public override string ToString() =>
        $"SafeModeStatusResponse {{ IsActive = {IsActive}, ActivatedAt = {ActivatedAt}, "
        + $"InactivityThresholdMinutes = {InactivityThresholdMinutes}, MinInactivityThresholdMinutes = {MinInactivityThresholdMinutes}, LastActivityAt = {LastActivityAt}, "
        + $"TrustedContactIds = {TrustedContactIds} }}";

    public static bool operator ==(SafeModeStatusResponse? left, SafeModeStatusResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SafeModeStatusResponse? left, SafeModeStatusResponse? right) => !(left == right);
}
