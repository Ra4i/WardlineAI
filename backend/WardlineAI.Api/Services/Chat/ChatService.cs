using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// Conversation storage for the companion chat feature (TASK-018), kept
// separate from ChatHub for the same reason every other feature in this app
// keeps persistence out of its transport layer: a hub method is hard to
// unit test and easy to get wrong under concurrency, and none of that has
// anything to do with what a conversation actually is.
public sealed class ChatService(WardlineDbContext database, TimeProvider clock)
{
    // Which persona bank the caller speaks with, from their own stored mode
    // (TASK-006) — never a value the client can choose or override, so a
    // parent-mode account cannot be handed the psychologist's bank by
    // accident, or the other way round. See ResponseBankRepository.ForMode
    // and CrisisSafety.PointerFor for the mapping and why an unset or friend
    // mode falls back to psychologist.
    public async Task<UserMode?> ResolveModeAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.Users
            .Where(u => u.Id == userId)
            .Select(u => u.Mode)
            .SingleOrDefaultAsync(cancellationToken);

    // The caller's own ongoing conversation, or null if they have never
    // chatted before. Never creates one — opening the chat screen and
    // peeking at where a conversation stands are both reads, and starting a
    // conversation is SendMessage's job alone.
    public async Task<Conversation?> FindActiveConversationAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await database.Conversations
            .Where(c => c.UserId == userId && c.EndedAt == null)
            .OrderByDescending(c => c.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    // One ongoing conversation per user — never many at once. TASK-018 asks
    // for a conversation a person can leave and come back to, and "which one"
    // is only a real question if more than one can be open; keeping a single
    // unended conversation is what makes "resumable across sessions" mean
    // exactly one thing rather than requiring a picker nobody asked for.
    public async Task<Conversation> GetOrCreateActiveConversationAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var conversation = await FindActiveConversationAsync(userId, cancellationToken);

        if (conversation is not null)
        {
            return conversation;
        }

        var now = clock.GetUtcNow();

        conversation = new Conversation
        {
            UserId = userId,
            StartedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

        database.Conversations.Add(conversation);

        await database.SaveChangesAsync(cancellationToken);

        return conversation;
    }

    // Stores one turn, from either side. The row is what makes the
    // conversation "persisted and resumable across sessions" — everything a
    // reconnect needs to pick up where it left off is here and nowhere else.
    //
    // emotionTag is read on the user's own turn — the trained classifier's
    // reading of what they wrote (TASK-034), or "neutral" if it could not be
    // reached — and left null for the assistant's reply, which has no
    // emotion of its own to tag.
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

    // The most recent bot replies in a conversation, newest first — lets the
    // orchestrator know whether the crisis pointer was shown recently
    // without adding conversation state to the schema.
    public async Task<List<string>> RecentAssistantMessagesAsync(
        Guid conversationId, int count, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == MessageRoles.Assistant)
            .OrderByDescending(m => m.CreatedAt)
            .Take(count)
            .Select(m => m.Content)
            .ToListAsync(cancellationToken);

    // The caller's own messages, oldest first — what the chat screen loads
    // when it opens. Scoped to the conversation the caller already owns, so
    // there is nothing here for a stranger's conversation id to leak.
    public async Task<IReadOnlyList<Message>> HistoryAsync(
        Guid conversationId, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
}
