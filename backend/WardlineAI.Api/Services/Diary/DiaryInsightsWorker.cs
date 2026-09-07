using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Diary;

// Drains the refresh queue: the other half of keeping analysis off the
// diary-save path.
//
// A diary save drops a user id into DiaryInsightsQueue and returns. This picks
// it up afterwards, opens its own scope, and does the work — so the person who
// wrote the entry waited on a database insert and nothing else, and their
// insights catch up a moment later.
//
// One at a time, deliberately. The queue is a single-reader channel and this is
// its only reader, so two analyses for one person cannot run at once through
// this path, and a burst of saves cannot turn into a burst of concurrent calls
// to the AI service.
public sealed class DiaryInsightsWorker(
    IServiceScopeFactory scopeFactory,
    DiaryInsightsQueue queue,
    IOptions<DiaryInsightsOptions> options,
    ILogger<DiaryInsightsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            // Nothing drains the queue, so the controller's writes fill it and
            // are then dropped — which is exactly the behaviour a full queue
            // already has, and is harmless because nothing is waiting on them.
            logger.LogInformation(
                "Background diary analysis is disabled; the insights queue will not be drained.");

            return;
        }

        try
        {
            await foreach (var userId in queue.ReadAllAsync(stoppingToken))
            {
                await RefreshAsync(userId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown. Whatever is still queued is dropped, and the nightly
            // sweep finds those people tomorrow — a queued refresh is a request
            // to look again, not data anyone is waiting on.
        }
    }

    private async Task RefreshAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            // Its own scope per user: this class outlives any request and the
            // DbContext inside must not.
            using var scope = scopeFactory.CreateScope();

            var insights = scope.ServiceProvider.GetRequiredService<DiaryInsightsService>();

            await insights.RefreshAsync(userId, force: false, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // One person's failure must not end the loop — an unhandled
            // exception here would stop the worker for everyone until the next
            // deployment, and nothing would say so except insights quietly
            // ceasing to update.
            logger.LogError(
                exception,
                "Could not refresh diary insights for user {UserId}. The queue continues.",
                userId);
        }
    }
}
