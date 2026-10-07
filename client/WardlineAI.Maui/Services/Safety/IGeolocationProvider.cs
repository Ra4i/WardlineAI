namespace WardlineAI.Maui.Services.Safety;

public readonly record struct GeoPosition(double Latitude, double Longitude);

public interface IGeolocationProvider
{
    Task<bool> RequestPermissionAsync();

    Task<GeoPosition?> GetCurrentLocationAsync(CancellationToken cancellationToken = default);
}
