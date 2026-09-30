namespace WardlineAI.Maui.Services.Safety;

public sealed class DeviceGeolocationProvider : IGeolocationProvider
{
    public async Task<bool> RequestPermissionAsync()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();

            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            return status == PermissionStatus.Granted;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task<GeoPosition?> GetCurrentLocationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15));
            var location = await Geolocation.Default.GetLocationAsync(request, cancellationToken);

            return location is null ? null : new GeoPosition(location.Latitude, location.Longitude);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested is false)
        {
            return null;
        }
    }
}
