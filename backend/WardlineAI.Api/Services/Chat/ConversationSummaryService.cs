using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Chat;

// Keeps a conversation's rolling summary: once more than SummarizeThreshold
// messages have fallen out of the history window without being summarized,
// the oldest of them are folded into Conversation.Summary by the AI service's
// POST /summarize. Runs off the reply path (ConversationSummaryWorker), and a
// failure only means the next turn tries again.
//
// The summary is stored as plaintext, the same as the messages it is made from.
public sealed class ConversationSummaryService(
    WardlineDbContext database,
    AiChatClient aiChat,
    TimeProvider clock,
    IOptions<ChatOptions> options,
    ILogger<ConversationSummaryService> logger)
{
    // True when a new summary was stored.
    public async Task<bool> SummarizeIfDueAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        var conversation = await database.Conversations
            .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

        if (conversation is null)
        {
            return false;
        }

        // The oldest message still inside the window; everything before it is outside.
        var windowStart = await database.Messages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Skip(settings.HistoryWindow - 1)
            .Select(m => (DateTimeOffset?)m.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (windowStart is null)
        {
            return false;
        }

        var summarizedUpTo = conversation.SummaryUpTo;

        var pending = database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                && m.CreatedAt < windowStart
                && (summarizedUpTo == null || m.CreatedAt > summarizedUpTo));

        if (await pending.CountAsync(cancellationToken) <= settings.SummarizeThreshold)
        {
            return false;
        }

        var batch = Fold(
            await pending
                .OrderBy(m => m.CreatedAt)
                .Take(settings.SummarizeMaxMessages)
                .ToListAsync(cancellationToken),
            settings);

        var summary = await aiChat.SummarizeAsync(
            conversation.Summary,
            [.. batch.Select(m => new ChatTurnMessage(m.Role, ChatHistoryWindow.Cap(m.Content.Trim(), settings.MaxPromptMessageChars)))],
            cancellationToken);

        if (summary is null)
        {
            logger.LogWarning(
                "Conversation {ConversationId} could not be summarized; the next turn will try again.",
                conversationId);

            return false;
        }

        conversation.Summary = ChatHistoryWindow.Cap(summary, settings.MaxSummaryChars);
        conversation.SummaryUpTo = batch[^1].CreatedAt;
        conversation.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Folded {Count} messages into the summary of conversation {ConversationId}.",
            batch.Count,
            conversationId);

        return true;
    }

    // The oldest messages that fit one request; at least one, so a single long
    // message can never stall the summary.
    private static List<Message> Fold(List<Message> oldestFirst, ChatOptions settings)
    {
        var batch = new List<Message>();
        var chars = 0;

        foreach (var message in oldestFirst.Where(m => !string.IsNullOrWhiteSpace(m.Content)))
        {
            var length = Math.Min(message.Content.Length, settings.MaxPromptMessageChars);

            if (batch.Count > 0 && chars + length > settings.SummarizeMaxChars)
            {
                break;
            }

            batch.Add(message);
            chars += length;
        }

        return batch.Count > 0 ? batch : [.. oldestFirst.Take(1)];
    }
}
