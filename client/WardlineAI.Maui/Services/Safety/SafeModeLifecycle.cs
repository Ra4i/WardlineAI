namespace WardlineAI.Maui.Services.Safety;

// Keeps the Safe Mode banner and the location timer in step with what the
// server says, from the moment the app opens rather than from the moment the
// Safe Mode page is first shown. The server is the source of truth: the timer
// died with the process, but Safe Mode stayed on there.
public sealed class SafeModeLifecycle(
    SafeModeService safeMode, SafeModeLocationTimer timer, SafeModeIndicator indicator)
{
    // App launch: if Safe Mode is on, show the banner and (re)start the timer,
    // whose first tick reports a location straight away.
    public Task OnLaunchAsync(CancellationToken cancellationToken = default) =>
        SyncAsync(reportNow: false, cancellationToken);

    // Coming back to the foreground is activity: report a location now rather
    // than waiting for the next tick.
    public Task OnResumeAsync(CancellationToken cancellationToken = default) =>
        SyncAsync(reportNow: true, cancellationToken);

    // After something that can change the server answer without this device
    // asking for it (deleting a trusted contact): bring the banner and timer in
    // step, without reporting a location.
    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        SyncAsync(reportNow: false, cancellationToken);

    private async Task SyncAsync(bool reportNow, CancellationToken cancellationToken)
    {
        SafeModeStatus status;

        try
        {
            status = await safeMode.GetStatusAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Offline or not signed in yet: leave the banner and timer as they
            // are rather than guess. The next resume asks again.
            return;
        }

        indicator.IsActive = status.IsActive;

        if (!status.IsActive)
        {
            await timer.StopAsync();

            return;
        }

        var wasRunning = timer.IsRunning;

        timer.Start(SafeModeLocationTimer.DefaultInterval);

        // A timer that has only just started already reports on its first tick.
        if (reportNow && wasRunning)
        {
            await timer.PingNowAsync(cancellationToken);
        }
    }
}
