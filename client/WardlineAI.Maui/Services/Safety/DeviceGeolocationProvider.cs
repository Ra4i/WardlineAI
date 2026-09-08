namespace WardlineAI.Maui.Services.Safety;

public sealed class DeviceGeolocationProvider : IGeolocationProvider
{
    // RULE (TASK-023): a denied permission must be handled gracefully, never
    // crash the app. Permissions.CheckStatusAsync/RequestAsync do not only
    // ever return Denied for "no" — a missing manifest entry, or a platform
    // quirk on a given OEM build, surfaces as a thrown PermissionException
    // instead, and an unhandled exception here takes down the whole app the
    // instant someone taps the Safe Mode switch. Both paths mean the same
    // thing to the caller: permission is not available right now.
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
            // A denied permission, a disabled location service, or a sensor
            // that timed out — all read the same way to a tick that will
            // simply try again at the next interval.
            return null;
        }
    }
}
