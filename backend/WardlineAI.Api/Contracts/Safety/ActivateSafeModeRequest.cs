namespace WardlineAI.Api.Contracts.Safety;

// At least one trusted contact is required: Safe Mode with nobody designated
// to watch it is not opt-in location sharing, it is a location logger with no
// reader — see SafeModeController.Activate.
public sealed class ActivateSafeModeRequest : IEquatable<ActivateSafeModeRequest>
{
    public List<string>? TrustedContactIds { get; init; }
    public int? InactivityThresholdMinutes { get; init; }

    public ActivateSafeModeRequest(List<string>? trustedContactIds, int? inactivityThresholdMinutes)
    {
        TrustedContactIds = trustedContactIds;
        InactivityThresholdMinutes = inactivityThresholdMinutes;
    }

    public bool Equals(ActivateSafeModeRequest? other) =>
        other is not null
        && EqualityComparer<List<string>?>.Default.Equals(TrustedContactIds, other.TrustedContactIds)
        && EqualityComparer<int?>.Default.Equals(InactivityThresholdMinutes, other.InactivityThresholdMinutes);

    public override bool Equals(object? obj) => Equals(obj as ActivateSafeModeRequest);

    public override int GetHashCode() => HashCode.Combine(TrustedContactIds, InactivityThresholdMinutes);

    public override string ToString() =>
        $"ActivateSafeModeRequest {{ TrustedContactIds = {TrustedContactIds}, InactivityThresholdMinutes = {InactivityThresholdMinutes} }}";

    public static bool operator ==(ActivateSafeModeRequest? left, ActivateSafeModeRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ActivateSafeModeRequest? left, ActivateSafeModeRequest? right) => !(left == right);
}
