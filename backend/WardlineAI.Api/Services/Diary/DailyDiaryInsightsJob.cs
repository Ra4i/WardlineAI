using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Diary;

// Retakes stale diary readings once a night.
//
// The queue worker covers people who are actively writing. This covers everyone
// else: someone who wrote for three weeks and then stopped still has a reading,
// and a reading is only as good as the window it was taken over. Without a
// sweep, the screen would show them a statement about weeks that have since
// passed, indefinitely.
//
// Structured like DailyTaskAdaptationJob, and for the same reason: the job owns
// the clock and nothing else, so RunOnceAsync is the seam that lets everything
// below it be tested without waiting for 4am.
public sealed class DailyDiaryInsightsJob(
    IServiceScopeFactory scopeFactory,
    IOptions<DiaryInsightsOptions> options,
    TimeProvider clock,
    ILogger<DailyDiaryInsightsJob> logger) : BackgroundService
{
    private readonly DiaryInsightsOptions _options = options.Value;

    // One sweep. Public because this is what the schedule is: a test that drives
    // it directly exercises the same code path 4am does, without a timer in it
    // to make the result depend on how long the test took.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        // Its own scope: this class outlives any request, and the DbContext
        // inside must not.
        using var scope = scopeFactory.CreateScope();

        var insights = scope.ServiceProvider.GetRequiredService<DiaryInsightsService>();

        return await insights.RefreshDueAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("The nightly diary insights sweep is disabled; it will not run.");

            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = UntilNextRun(clock.GetUtcNow());

            logger.LogInformation("The next diary insights sweep is in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Shutdown. Not a fault, and nothing half-written to undo: each
                // person's reading is stored on its own.
                return;
            }

            try
            {
                var refreshed = await RunOnceAsync(stoppingToken);

                logger.LogInformation("Diary insights were refreshed for {UserCount} people.", refreshed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down with it. Tonight's
                // readings stand; tomorrow's sweep tries again.
                logger.LogError(exception, "The diary insights sweep failed. Retrying tomorrow.");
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
