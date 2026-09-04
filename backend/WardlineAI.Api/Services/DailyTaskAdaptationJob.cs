using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services;

// Runs the adaptation sweep once a night.
//
// The job owns the clock and nothing else. Which plans are due, what their next
// tasks are, and how they are stored all live in TaskAdaptationService and, past
// that, in the AI service — so this class has one decision to make (when) and
// RunOnceAsync is the seam that lets everything below it be tested without
// waiting for 3am.
public sealed class DailyTaskAdaptationJob(
    IServiceScopeFactory scopeFactory,
    IOptions<AdaptationOptions> options,
    TimeProvider clock,
    ILogger<DailyTaskAdaptationJob> logger) : BackgroundService
{
    private readonly AdaptationOptions _options = options.Value;

    // One sweep. Public because this is what the schedule is: a test that drives
    // it directly is testing the same code path 3am does, without a timer in it
    // to make the result depend on how long the test took.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        // Its own scope: this class outlives any request, and the DbContext
        // inside must not.
        using var scope = scopeFactory.CreateScope();

        var adaptation = scope.ServiceProvider.GetRequiredService<TaskAdaptationService>();

        return await adaptation.AdaptDuePlansAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("Nightly task adaptation is disabled; the job will not run.");

            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = UntilNextRun(clock.GetUtcNow());

            logger.LogInformation(
                "The next task adaptation sweep is in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Shutdown. Not a fault, and nothing half-written to undo: each
                // plan's batch is saved on its own.
                return;
            }

            try
            {
                var adapted = await RunOnceAsync(stoppingToken);

                logger.LogInformation("Task adaptation appended tasks to {PlanCount} plans.", adapted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down with it — an
                // unhandled exception here would end the loop, and adaptation
                // would silently stop for everyone until the next deployment.
                // Tonight's plans keep their tasks; tomorrow's sweep tries again.
                logger.LogError(exception, "The task adaptation sweep failed. Retrying tomorrow.");
            }
        }
    }

    // The wait until the next configured hour, always at least a minute.
    //
    // A run that finishes inside its own hour would otherwise compute a delay of
    // zero and sweep again immediately; the floor makes that impossible without
    // needing to track when the last run happened.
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
