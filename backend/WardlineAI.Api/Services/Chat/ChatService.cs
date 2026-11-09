using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Services.Chat;

// The only place chat content is encrypted or decrypted. Everything above it
// works with StoredMessage, which already holds plaintext, so no caller can
// read it off a tracked entity and write it back.
public sealed class ChatService(
    WardlineDbContext database, TimeProvider clock, IEncryptionService encryption)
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

    // Content goes in encrypted and the plaintext column is left null, so a
    // turn stored after this change never writes readable text again.
    public async Task<Message> AppendMessageAsync(
        Guid conversationId,
        string role,
        string content,
        string? emotionTag,
        CancellationToken cancellationToken,
        bool containsCrisisPointer = false)
    {
        var message = new Message
        {
            ConversationId = conversationId,
            Role = role,
            EncryptedContent = encryption.Encrypt(content),
            Content = null,
            ContainsCrisisPointer = containsCrisisPointer,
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

    // Whether the 112 pointer went out in the last `turns` replies.
    //
    // This used to read those replies and test their text. It reads the flag
    // now, which means the crisis pointer's cooldown no longer depends on
    // decryption succeeding — a message that cannot be decrypted must not be
    // able to suppress or force a pointer.
    public async Task<bool> CrisisPointerShownRecentlyAsync(
        Guid conversationId, int turns, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == MessageRoles.Assistant)
            .OrderByDescending(m => m.CreatedAt)
            .Take(turns)
            .AnyAsync(m => m.ContainsCrisisPointer, cancellationToken);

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
    public async Task<List<StoredMessage>> UnsummarizedMessagesAsync(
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

        return Decrypted(newestFirst);
    }

    public async Task<IReadOnlyList<StoredMessage>> HistoryAsync(
        Guid conversationId, CancellationToken cancellationToken) =>
        Decrypted(await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken));

    // Decrypts in order. A row the backfill has not reached yet still has its
    // plaintext, so it is read from there; a row with neither is dropped
    // rather than shown as an empty bubble.
    //
    // A DecryptionException is NOT swallowed: a wrong key version has to
    // surface, and the chat's own failure state is what the user sees
    // (ChatTurnOrchestrator, ChatPage).
    private List<StoredMessage> Decrypted(IEnumerable<Message> messages)
    {
        var decrypted = new List<StoredMessage>();

        foreach (var message in messages)
        {
            var content = message.EncryptedContent is { } ciphertext
                ? encryption.Decrypt(ciphertext)
                : message.Content;

            if (string.IsNullOrEmpty(content))
            {
                continue;
            }

            decrypted.Add(new StoredMessage(message.Role, content, message.CreatedAt));
        }

        return decrypted;
    }

    // The oldest messages a summary batch may draw from: after `summarizedUpTo`
    // and before `windowStart`, oldest first, decrypted. The summary worker
    // measures and cuts on real text, so it needs plaintext, not bytes.
    public async Task<List<StoredMessage>> DecryptedRangeAsync(
        Guid conversationId,
        DateTimeOffset? summarizedUpTo,
        DateTimeOffset windowStart,
        int max,
        CancellationToken cancellationToken) =>
        Decrypted(await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                && m.CreatedAt < windowStart
                && (summarizedUpTo == null || m.CreatedAt > summarizedUpTo))
            .OrderBy(m => m.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken));

    // The conversation's rolling summary as text, or null when it has none.
    public string? SummaryOf(Conversation conversation) =>
        conversation.EncryptedSummary is { } ciphertext
            ? encryption.Decrypt(ciphertext)
            : conversation.Summary;

    // Replaces the rolling summary, encrypted, and clears any plaintext the
    // backfill had not yet moved.
    public void SetSummary(Conversation conversation, string summary)
    {
        conversation.EncryptedSummary = encryption.Encrypt(summary);
        conversation.Summary = null;
    }
}
