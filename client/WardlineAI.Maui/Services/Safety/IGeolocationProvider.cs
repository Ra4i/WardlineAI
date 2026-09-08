namespace WardlineAI.Maui.Services.Safety;

public readonly record struct GeoPosition(double Latitude, double Longitude);

// Split from its implementation the way ISessionStore is from
// SecureSessionStore: this interface is Microsoft.Maui-free, so
// SafeModeLocationTimer's use of it stays testable off a device, while the
// concrete permission-and-sensor handling — DeviceGeolocationProvider — lives
// in the app.
public interface IGeolocationProvider
{
    // Asked once, before Safe Mode is allowed to turn on — see SafeModePage.
    // Denied means Safe Mode must not start rather than starting and quietly
    // sending nothing, which is the one failure mode this feature must never
    // have: a person who believes Safe Mode is watching them when it is not.
    Task<bool> RequestPermissionAsync();

    // Null means no position could be obtained for this one tick — a timeout,
    // a lost fix. The timer treats that as "skip this tick", not as a reason
    // to stop, since permission was already confirmed before the timer ever
    // started.
    Task<GeoPosition?> GetCurrentLocationAsync(CancellationToken cancellationToken = default);
}
