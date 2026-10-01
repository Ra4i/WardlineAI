using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Progress;

public sealed class DailyProgressRollupJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ProgressOptions> options,
    TimeProvider clock,
    ILogger<DailyProgressRollupJob> logger) : BackgroundService
{
    private readonly ProgressOptions _options = options.Value;

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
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
                logger.LogError(exception, "The progress rollup failed. Retrying tomorrow.");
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
