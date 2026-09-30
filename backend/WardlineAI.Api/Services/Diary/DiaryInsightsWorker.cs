using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Diary;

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
        }
    }

    private async Task RefreshAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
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
            logger.LogError(
                exception,
                "Could not refresh diary insights for user {UserId}. The queue continues.",
                userId);
        }
    }
}
