namespace WardlineAI.Api.Entities.Chat;

public class Message
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = null!;
    public string Content { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }

    public string? EmotionTag { get; set; }

    public Conversation Conversation { get; set; } = null!;
}

public static class MessageRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
}
