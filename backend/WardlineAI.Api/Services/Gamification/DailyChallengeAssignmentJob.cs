using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Gamification;

// Runs the daily challenge assignment once a night, for the day about to
// start. Structured like DailyProgressRollupJob and the other nightly jobs:
// the job owns the clock and nothing else, so RunOnceAsync is the seam that
// lets everything below it be tested without waiting for the configured
// hour.
public sealed class DailyChallengeAssignmentJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ChallengeOptions> options,
    TimeProvider clock,
    ILogger<DailyChallengeAssignmentJob> logger) : BackgroundService
{
    private readonly ChallengeOptions _options = options.Value;

    // Its own scope: this class outlives any request, and the DbContext
    // inside must not.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();

        var assignment = scope.ServiceProvider.GetRequiredService<ChallengeAssignmentService>();

        return await assignment.RunOnceAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("The daily challenge assignment is disabled; it will not run.");

            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = UntilNextRun(clock.GetUtcNow());

            logger.LogInformation("The next challenge assignment is in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Shutdown. Not a fault, and nothing half-written to undo:
                // each user's assignment is stored on its own.
                return;
            }

            try
            {
                var assigned = await RunOnceAsync(stoppingToken);

                logger.LogInformation("The challenge assignment ran for {UserCount} people.", assigned);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down with it — anyone
                // it missed still gets a card from the read path's own
                // fallback (ChallengeAssignmentService.EnsureAssignedAsync)
                // the next time they ask, not just from tomorrow's retry.
                logger.LogError(exception, "The challenge assignment failed. Retrying tomorrow.");
            }
        }
    }

    // The wait until the next configured hour, always at least a minute — a
    // run that finishes inside its own hour would otherwise compute a delay
    // of zero and sweep again immediately.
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
