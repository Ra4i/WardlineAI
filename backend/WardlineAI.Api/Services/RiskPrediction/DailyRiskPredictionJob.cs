using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.RiskPrediction;

public sealed class DailyRiskPredictionJob(
    IServiceScopeFactory scopeFactory,
    IOptions<RiskPredictionOptions> options,
    TimeProvider clock,
    ILogger<DailyRiskPredictionJob> logger) : BackgroundService
{
    private readonly RiskPredictionOptions _options = options.Value;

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
                logger.LogError(exception, "The risk prediction sweep failed. Retrying tomorrow.");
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
