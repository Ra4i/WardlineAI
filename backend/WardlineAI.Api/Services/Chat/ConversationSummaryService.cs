using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Chat;

// Keeps a conversation's rolling summary: once more than SummarizeThreshold
// messages have fallen out of the history window without being summarized,
// the oldest of them are folded into Conversation.Summary by the AI service's
// POST /summarize. Runs off the reply path (ConversationSummaryWorker).
//
// SummaryUpTo moves only with a summary the AI service accepted. A failed or
// rejected one changes nothing, so its messages are still sent with every
// turn (ChatTurnOrchestrator), and the next turn tries again, at most
// SummarizeMaxAttempts times in a row (ConversationSummaryAttempts).
//
// The summary is encrypted at rest, the same as the messages it is made
// from: it is read and written only through ChatService, which owns the
// encryption, and never touches conversations.summary itself.
public sealed class ConversationSummaryService(
    WardlineDbContext database,
    ChatService chat,
    AiChatClient aiChat,
    ConversationSummaryAttempts attempts,
    TimeProvider clock,
    IOptions<ChatOptions> options,
    ILogger<ConversationSummaryService> logger)
{
    // True when a new summary was stored.
    public async Task<bool> SummarizeIfDueAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (attempts.FailuresInARow(conversationId) >= settings.SummarizeMaxAttempts)
        {
            return false;
        }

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
            await chat.DecryptedRangeAsync(
                conversationId, summarizedUpTo, windowStart.Value, settings.SummarizeMaxMessages, cancellationToken),
            settings);

        if (batch.Count == 0)
        {
            return false;
        }

        var summary = await aiChat.SummarizeAsync(
            chat.SummaryOf(conversation),
            [.. batch.Select(m => new ChatTurnMessage(m.Role, ChatHistoryWindow.Cap(m.Content.Trim(), settings.MaxPromptMessageChars)))],
            cancellationToken);

        if (summary is null)
        {
            var failures = attempts.RecordFailure(conversationId);

            if (failures >= settings.SummarizeMaxAttempts)
            {
                logger.LogWarning(
                    "Conversation {ConversationId} could not be summarized {Failures} times in a row; "
                    + "it is not tried again until the API restarts. Its messages are still sent with each turn.",
                    conversationId,
                    failures);
            }
            else
            {
                logger.LogWarning(
                    "Conversation {ConversationId} could not be summarized (attempt {Failures} of {MaxAttempts}); "
                    + "the next turn will try again.",
                    conversationId,
                    failures,
                    settings.SummarizeMaxAttempts);
            }

            return false;
        }

        chat.SetSummary(conversation, ChatHistoryWindow.Cap(summary, settings.MaxSummaryChars));
        conversation.SummaryUpTo = batch[^1].CreatedAt;
        conversation.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);

        attempts.RecordSuccess(conversationId);

        logger.LogInformation(
            "Folded {Count} messages into the summary of conversation {ConversationId}.",
            batch.Count,
            conversationId);

        return true;
    }

    // The oldest messages that fit one request, ending on a reply. Cut after a
    // question, a batch leaves the summary model that question last, and
    // BgGPT answered it instead of summarizing; and the answer, left first
    // after SummaryUpTo, would be dropped from the chat prompt, which may not
    // open on a reply. If not one reply fits, the first exchange goes alone,
    // however long, so it can never stall the summary.
    private static List<StoredMessage> Fold(List<StoredMessage> oldestFirst, ChatOptions settings)
    {
        var candidates = oldestFirst.Where(m => !string.IsNullOrWhiteSpace(m.Content)).ToList();
        var batch = new List<StoredMessage>();
        var chars = 0;

        foreach (var message in candidates)
        {
            var length = Math.Min(message.Content.Length, settings.MaxPromptMessageChars);

            if (batch.Count > 0 && chars + length > settings.SummarizeMaxChars)
            {
                break;
            }

            batch.Add(message);
            chars += length;
        }

        var lastReply = batch.FindLastIndex(m => m.Role == MessageRoles.Assistant);

        if (lastReply >= 0)
        {
            return batch.GetRange(0, lastReply + 1);
        }

        var firstReply = candidates.FindIndex(m => m.Role == MessageRoles.Assistant);

        return firstReply >= 0 ? candidates.GetRange(0, firstReply + 1) : [.. oldestFirst.Take(1)];
    }
}
