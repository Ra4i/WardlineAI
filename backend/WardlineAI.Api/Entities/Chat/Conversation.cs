namespace WardlineAI.Api.Entities.Chat;

public class Conversation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? Title { get; set; }

    // The persona this conversation is held with; each mode resumes its own.
    public UserMode? Mode { get; set; }

    // Rolling summary of the messages older than the history window, and the
    // CreatedAt of the last message folded into it (ConversationSummaryService).
    public string? Summary { get; set; }
    public DateTimeOffset? SummaryUpTo { get; set; }

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
    public ICollection<Message> Messages { get; set; } = [];
}
