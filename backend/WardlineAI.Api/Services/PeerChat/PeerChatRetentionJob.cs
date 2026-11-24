using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.PeerChat;

// Deletes peer chat messages (and their reports) older than
// PeerChat:RetentionDays. It looks every SweepIntervalMinutes rather than once
// a day at a set hour: the delete is by age, so a sweep with nothing to do is
// one cheap query, and a server that was down at 03:00 does not skip a day.
public sealed class PeerChatRetentionJob(
    IServiceScopeFactory scopeFactory,
    IOptions<PeerChatOptions> options,
    ILogger<PeerChatRetentionJob> logger) : BackgroundService
{
    private readonly PeerChatOptions _options = options.Value;

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();

        var peerChat = scope.ServiceProvider.GetRequiredService<PeerChatService>();

        return await peerChat.PruneAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled || !_options.RetentionJobEnabled)
        {
            logger.LogInformation("The peer chat retention job is disabled; it will not run.");

            return;
        }

        var interval = TimeSpan.FromMinutes(_options.SweepIntervalMinutes);

        // A short pause first, so the sweep does not compete with the
        // migration and the first requests at startup.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await RunOnceAsync(stoppingToken);

                if (deleted > 0)
                {
                    logger.LogInformation(
                        "The peer chat retention job deleted {Count} messages older than {Days} days.",
                        deleted,
                        _options.RetentionDays);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The peer chat retention sweep failed. Trying again next time.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
