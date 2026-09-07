using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Progress;

// Runs the progress rollup once a night, for the day that just finished.
//
// Structured like DailyTaskAdaptationJob and DailyDiaryInsightsJob, and for the
// same reason: the job owns the clock and nothing else, so RunOnceAsync is the
// seam that lets everything below it be tested without waiting for the
// configured hour.
public sealed class DailyProgressRollupJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ProgressOptions> options,
    TimeProvider clock,
    ILogger<DailyProgressRollupJob> logger) : BackgroundService
{
    private readonly ProgressOptions _options = options.Value;

    // One sweep, over yesterday. Public because this is what the schedule is: a
    // test that drives it directly is testing the same code path the configured
    // hour takes, without a timer in it to make the result depend on how long
    // the test took.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        // Its own scope: this class outlives any request, and the DbContext
        // inside must not.
        using var scope = scopeFactory.CreateScope();

        var rollup = scope.ServiceProvider.GetRequiredService<ProgressRollupService>();

        return await rollup.RunOnceAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("The nightly progress rollup is disabled; it will not run.");

            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = UntilNextRun(clock.GetUtcNow());

            logger.LogInformation("The next progress rollup is in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Shutdown. Not a fault, and nothing half-written to undo: each
                // user's snapshot is stored on its own.
                return;
            }

            try
            {
                var rolled = await RunOnceAsync(stoppingToken);

                logger.LogInformation("The progress rollup wrote snapshots for {UserCount} people.", rolled);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down with it. Last
                // night's snapshots stand; tomorrow's sweep tries again — for
                // tomorrow's day, since a rollup is always about the day that
                // just finished, never a backlog it tries to catch up on.
                logger.LogError(exception, "The progress rollup failed. Retrying tomorrow.");
            }
        }
    }

    // The wait until the next configured hour, always at least a minute — a run
    // that finishes inside its own hour would otherwise compute a delay of zero
    // and sweep again immediately.
    private TimeSpan UntilNextRun(DateTimeOffset now)
    {
        var next = new DateTimeOffset(
            now.Year, now.Month, now.Day, _options.RunAtUtcHour, 0, 0, TimeSpan.Zero);

        if (next <= now)
        {
            next = next.AddDays(1);
        }

        var delay = next - now;

        return delay < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : delay;
    }
}
