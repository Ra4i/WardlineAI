using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Gamification;

public sealed class DailyChallengeAssignmentJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ChallengeOptions> options,
    TimeProvider clock,
    ILogger<DailyChallengeAssignmentJob> logger) : BackgroundService
{
    private readonly ChallengeOptions _options = options.Value;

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
                logger.LogError(exception, "The challenge assignment failed. Retrying tomorrow.");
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
