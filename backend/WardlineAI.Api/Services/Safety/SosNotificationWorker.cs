using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Safety;

public sealed class SosNotificationWorker(
    IServiceScopeFactory scopeFactory,
    SosNotificationQueue queue,
    IOptions<SosNotificationOptions> options,
    ILogger<SosNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("SOS notification delivery is disabled; the queue will not be drained.");

            return;
        }

        try
        {
            await foreach (var sosEventId in queue.ReadAllAsync(stoppingToken))
            {
                await NotifyAsync(sosEventId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task NotifyAsync(Guid sosEventId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();

            var notifications = scope.ServiceProvider.GetRequiredService<SosNotificationService>();

            await notifications.NotifyAsync(sosEventId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not deliver SOS notification for event {SosEventId}.", sosEventId);
        }
    }
}
