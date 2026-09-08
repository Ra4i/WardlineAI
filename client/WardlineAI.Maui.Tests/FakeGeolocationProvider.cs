namespace WardlineAI.Maui.Tests;

public sealed class FakeGeolocationProvider : IGeolocationProvider
{
    public bool PermissionGranted { get; set; } = true;

    public GeoPosition? NextPosition { get; set; } = new GeoPosition(42.0, 23.0);

    public int LocationRequests { get; private set; }

    public Task<bool> RequestPermissionAsync() => Task.FromResult(PermissionGranted);

    public Task<GeoPosition?> GetCurrentLocationAsync(CancellationToken cancellationToken = default)
    {
        LocationRequests++;

        return Task.FromResult(NextPosition);
    }
}
