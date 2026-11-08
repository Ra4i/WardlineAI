using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

public sealed class ChatService(WardlineDbContext database, TimeProvider clock)
{
    public async Task<UserMode?> ResolveModeAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.Users
            .Where(u => u.Id == userId)
            .Select(u => u.Mode)
            .SingleOrDefaultAsync(cancellationToken);

    // Each persona keeps its own conversation: switching mode and back resumes
    // where that persona left off.
    public async Task<Conversation?> FindActiveConversationAsync(
        Guid userId, UserMode? mode, CancellationToken cancellationToken) =>
        await database.Conversations
            .Where(c => c.UserId == userId && c.Mode == mode && c.EndedAt == null)
            .OrderByDescending(c => c.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Conversation> GetOrCreateActiveConversationAsync(
        Guid userId, UserMode? mode, CancellationToken cancellationToken)
    {
        var conversation = await FindActiveConversationAsync(userId, mode, cancellationToken);

        if (conversation is not null)
        {
            return conversation;
        }

        var now = clock.GetUtcNow();

        conversation = new Conversation
        {
            UserId = userId,
            Mode = mode,
            StartedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

        database.Conversations.Add(conversation);

        await database.SaveChangesAsync(cancellationToken);

        return conversation;
    }

    // Ends the persona's open conversation, if any; the next message starts a
    // fresh one. Nothing is deleted.
    public async Task<bool> EndActiveConversationAsync(
        Guid userId, UserMode? mode, CancellationToken cancellationToken)
    {
        var conversation = await FindActiveConversationAsync(userId, mode, cancellationToken);

        if (conversation is null)
        {
            return false;
        }

        var now = clock.GetUtcNow();

        conversation.EndedAt = now;
        conversation.UpdatedAt = now;

        await database.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<Message> AppendMessageAsync(
        Guid conversationId, string role, string content, string? emotionTag, CancellationToken cancellationToken)
    {
        var message = new Message
        {
            ConversationId = conversationId,
            Role = role,
            Content = content,
            EmotionTag = emotionTag,
            CreatedAt = clock.GetUtcNow(),
        };

        database.Messages.Add(message);

        await database.SaveChangesAsync(cancellationToken);

        return message;
    }

    // The user's message is stored on arrival, before it is classified.
    public async Task SetEmotionTagAsync(Message message, string emotionTag, CancellationToken cancellationToken)
    {
        message.EmotionTag = emotionTag;

        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<string>> RecentAssistantMessagesAsync(
        Guid conversationId, int count, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == MessageRoles.Assistant)
            .OrderByDescending(m => m.CreatedAt)
            .Take(count)
            .Select(m => m.Content)
            .ToListAsync(cancellationToken);

    // How many of the user's own messages came after `after`. Used for the
    // soft check-in cooldown: one turn is one user message.
    public async Task<int> CountUserMessagesAfterAsync(
        Guid conversationId, DateTimeOffset after, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                && m.Role == MessageRoles.User
                && m.CreatedAt > after)
            .CountAsync(cancellationToken);

    // Every message after `summarizedUpTo` (all of them when there is no
    // summary yet), at most the latest `max`, oldest first. Queried newest
    // first so Take keeps the right end, then put back in order: a model given
    // history backwards answers the wrong message.
    public async Task<List<Message>> UnsummarizedMessagesAsync(
        Guid conversationId, DateTimeOffset? summarizedUpTo, int max, CancellationToken cancellationToken)
    {
        var newestFirst = await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                && (summarizedUpTo == null || m.CreatedAt > summarizedUpTo))
            .OrderByDescending(m => m.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken);

        newestFirst.Reverse();

        return newestFirst;
    }

    public async Task<IReadOnlyList<Message>> HistoryAsync(
        Guid conversationId, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
}
