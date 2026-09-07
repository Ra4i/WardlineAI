namespace WardlineAI.Api.Entities.Chat;

public class Message
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = null!;
    public string Content { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }

    // A placeholder read on the user's own turn — TASK-019 replaces this
    // with the real emotion taxonomy. Null on an assistant row: a canned
    // flow reply has no emotion of its own to tag, and null on a user row
    // simply means no reading was available for that turn.
    public string? EmotionTag { get; set; }

    public Conversation Conversation { get; set; } = null!;
}

// Who a message is from. Only ever set server-side — never accepted from a
// client — so unlike a value that arrives over the wire from an external
// system (a risk level, a diary insight status), there is no unknown-value
// case to guard against here.
public static class MessageRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
}
