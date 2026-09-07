using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.RiskPrediction;

// Forecasts risk for everyone due, once a night.
//
// Structured like DailyDiaryInsightsJob, and for the same reason: the job
// owns the clock and nothing else, so RunOnceAsync is the seam that lets
// everything below it be tested without waiting for the configured hour.
// This feature has no on-demand path at all — TASK-021 requires it to run as
// a scheduled job and never inline with a live chat turn or a diary save —
// so this sweep is the only thing that ever produces a forecast.
public sealed class DailyRiskPredictionJob(
    IServiceScopeFactory scopeFactory,
    IOptions<RiskPredictionOptions> options,
    TimeProvider clock,
    ILogger<DailyRiskPredictionJob> logger) : BackgroundService
{
    private readonly RiskPredictionOptions _options = options.Value;

    // One sweep. Public because this is what the schedule is: a test that
    // drives it directly exercises the same code path the configured hour
    // does, without a timer in it to make the result depend on how long the
    // test took.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();

        var predictions = scope.ServiceProvider.GetRequiredService<RiskPredictionService>();

        return await predictions.RefreshDueAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("The nightly risk prediction sweep is disabled; it will not run.");

            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = UntilNextRun(clock.GetUtcNow());

            logger.LogInformation("The next risk prediction sweep is in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Shutdown. Not a fault, and nothing half-written to undo:
                // each person's forecast is stored on its own.
                return;
            }

            try
            {
                var forecast = await RunOnceAsync(stoppingToken);

                logger.LogInformation("Risk was forecast for {UserCount} people.", forecast);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down with it.
                // Tonight's forecasts stand; tomorrow's sweep tries again.
                logger.LogError(exception, "The risk prediction sweep failed. Retrying tomorrow.");
            }
        }
    }

    // The wait until the next configured hour, always at least a minute — the
    // same arithmetic DailyDiaryInsightsJob uses.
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
