namespace WardlineAI.Maui.Services.Safety;

// Captures a location at a fixed interval and forwards it to the server while
// running, and captures nothing at all once stopped — not paused, not
// cached, nothing queued to send later. That second half is what makes
// Start/Stop the whole of Safe Mode's client-side retention story: there is
// no buffer here for a stopped timer to still be holding.
//
// Free of Microsoft.Maui types itself — everything platform-specific is
// behind IGeolocationProvider — so the loop's shape (one capture per tick,
// stops cleanly, never sends after Stop returns) is testable off a device.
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

    // Awaited, not fire-and-forget: a caller that turns Safe Mode off must be
    // able to know the last in-flight capture has finished before it reports
    // "nothing is being sent any more" as true.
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
            // Expected: the loop's own delay was cancelled.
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
                // A dropped connection or a refused post costs this tick, not
                // the whole session — the next tick, one interval away, tries
                // again on its own.
            }

            await Task.Delay(interval, clock, cancellationToken);
        }
    }
}
