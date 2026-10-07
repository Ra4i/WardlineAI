namespace WardlineAI.Maui.Services.Safety;

public sealed class SafeModeLocationTimer(
    IGeolocationProvider geolocation, SafeModeService safeMode, TimeProvider clock)
{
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

            await Task.Delay(interval, clock, cancellationToken);
        }
    }
}
