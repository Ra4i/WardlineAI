using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Chat;

public sealed class ConversationSummaryWorker(
    IServiceScopeFactory scopeFactory,
    ConversationSummaryQueue queue,
    IOptions<ChatOptions> options,
    ILogger<ConversationSummaryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.SummariesEnabled)
        {
            logger.LogInformation(
                "Conversation summaries are disabled; the summary queue will not be drained.");

            return;
        }

        try
        {
            await foreach (var conversationId in queue.ReadAllAsync(stoppingToken))
            {
                await SummarizeAsync(conversationId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SummarizeAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();

            var summaries = scope.ServiceProvider.GetRequiredService<ConversationSummaryService>();

            await summaries.SummarizeIfDueAsync(conversationId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Could not summarize conversation {ConversationId}. The queue continues.",
                conversationId);
        }
    }
}
