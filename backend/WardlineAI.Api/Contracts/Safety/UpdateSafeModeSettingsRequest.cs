namespace WardlineAI.Api.Contracts.Safety;

// Absent means "leave alone", the same rule PATCH /preferences follows.
public sealed class UpdateSafeModeSettingsRequest : IEquatable<UpdateSafeModeSettingsRequest>
{
    public List<string>? TrustedContactIds { get; init; }
    public int? InactivityThresholdMinutes { get; init; }

    public UpdateSafeModeSettingsRequest(List<string>? trustedContactIds, int? inactivityThresholdMinutes)
    {
        TrustedContactIds = trustedContactIds;
        InactivityThresholdMinutes = inactivityThresholdMinutes;
    }

    public bool Equals(UpdateSafeModeSettingsRequest? other) =>
        other is not null
        && EqualityComparer<List<string>?>.Default.Equals(TrustedContactIds, other.TrustedContactIds)
        && EqualityComparer<int?>.Default.Equals(InactivityThresholdMinutes, other.InactivityThresholdMinutes);

    public override bool Equals(object? obj) => Equals(obj as UpdateSafeModeSettingsRequest);

    public override int GetHashCode() => HashCode.Combine(TrustedContactIds, InactivityThresholdMinutes);

    public override string ToString() =>
        $"UpdateSafeModeSettingsRequest {{ TrustedContactIds = {TrustedContactIds}, "
        + $"InactivityThresholdMinutes = {InactivityThresholdMinutes} }}";

    public static bool operator ==(UpdateSafeModeSettingsRequest? left, UpdateSafeModeSettingsRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(UpdateSafeModeSettingsRequest? left, UpdateSafeModeSettingsRequest? right) => !(left == right);
}
