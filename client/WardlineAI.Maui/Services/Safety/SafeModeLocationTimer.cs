namespace WardlineAI.Maui.Services.Safety;

public sealed class SafeModeLocationTimer(
    IGeolocationProvider geolocation, SafeModeService safeMode, TimeProvider clock)
{
    // One ping every 5 minutes. The server's minimum threshold (15 minutes)
    // is three of these, so a single missed ping cannot raise an alert.
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(5);

    private CancellationTokenSource? _cancellation;
    private Task? _loop;

    public bool IsRunning => _cancellation is not null;

    public void Start(TimeSpan interval)
    {
        if (_cancellation is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        _loop = RunAsync(interval, _cancellation.Token);
    }

    public async Task StopAsync()
    {
        if (_cancellation is not { } cancellation)
        {
            return;
        }

        _cancellation = null;

        await cancellation.CancelAsync();

        try
        {
            await (_loop ?? Task.CompletedTask);
        }
        catch (OperationCanceledException)
        {
        }

        cancellation.Dispose();
        _loop = null;
    }

    private async Task RunAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await PingNowAsync(cancellationToken);

            await Task.Delay(interval, clock, cancellationToken);
        }
    }

    // One location report, now. The server counts it as proof of life, so the
    // app also sends one when it returns to the foreground.
    public async Task PingNowAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (await geolocation.GetCurrentLocationAsync(cancellationToken) is { } position)
            {
                await safeMode.PostLocationAsync(position.Latitude, position.Longitude, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
        }
    }
}
