namespace WardlineAI.Api.Contracts.Safety;

public sealed class LocationUpdateRequest : IEquatable<LocationUpdateRequest>
{
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }

    public LocationUpdateRequest(double? latitude, double? longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }

    public bool Equals(LocationUpdateRequest? other) =>
        other is not null
        && EqualityComparer<double?>.Default.Equals(Latitude, other.Latitude)
        && EqualityComparer<double?>.Default.Equals(Longitude, other.Longitude);

    public override bool Equals(object? obj) => Equals(obj as LocationUpdateRequest);

    public override int GetHashCode() => HashCode.Combine(Latitude, Longitude);

    public override string ToString() => $"LocationUpdateRequest {{ Latitude = {Latitude}, Longitude = {Longitude} }}";

    public static bool operator ==(LocationUpdateRequest? left, LocationUpdateRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(LocationUpdateRequest? left, LocationUpdateRequest? right) => !(left == right);
}
