using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services;

public sealed class DailyTaskAdaptationJob(
    IServiceScopeFactory scopeFactory,
    IOptions<AdaptationOptions> options,
    TimeProvider clock,
    ILogger<DailyTaskAdaptationJob> logger) : BackgroundService
{
    private readonly AdaptationOptions _options = options.Value;

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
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
                logger.LogError(exception, "The task adaptation sweep failed. Retrying tomorrow.");
            }
        }
    }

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
