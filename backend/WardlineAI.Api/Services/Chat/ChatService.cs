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

    public async Task<Conversation?> FindActiveConversationAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await database.Conversations
            .Where(c => c.UserId == userId && c.EndedAt == null)
            .OrderByDescending(c => c.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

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

    public async Task<List<string>> RecentAssistantMessagesAsync(
        Guid conversationId, int count, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == MessageRoles.Assistant)
            .OrderByDescending(m => m.CreatedAt)
            .Take(count)
            .Select(m => m.Content)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Message>> HistoryAsync(
        Guid conversationId, CancellationToken cancellationToken) =>
        await database.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
}
