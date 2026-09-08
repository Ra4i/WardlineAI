using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Safety;

// Runs the inactivity sweep on a short, fixed interval rather than once a
// night like DailyTaskAdaptationJob — a person who stopped moving twenty
// minutes ago cannot wait for 3am to be checked on.
//
// Same shape as DailyTaskAdaptationJob otherwise: the job owns only the
// timing, RunOnceAsync is the seam a test drives directly, and a failed sweep
// logs and waits for the next tick rather than taking the loop down.
public sealed class SafeModeInactivityCheckJob(
    IServiceScopeFactory scopeFactory,
    IOptions<SafeModeOptions> options,
    TimeProvider clock,
    ILogger<SafeModeInactivityCheckJob> logger) : BackgroundService
{
    private readonly SafeModeOptions _options = options.Value;

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();

        var inactivity = scope.ServiceProvider.GetRequiredService<SafeModeInactivityService>();

        return await inactivity.CheckOnceAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("The Safe Mode inactivity sweep is disabled; the job will not run.");

            return;
        }

        var interval = TimeSpan.FromMinutes(_options.PollIntervalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                var alerted = await RunOnceAsync(stoppingToken);

                if (alerted > 0)
                {
                    logger.LogInformation("Safe Mode inactivity sweep alerted {Count} user(s).", alerted);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sweep must not take the job down — the next tick,
                // a minute or so away, tries again.
                logger.LogError(exception, "The Safe Mode inactivity sweep failed. Retrying next tick.");
            }
        }
    }
}
