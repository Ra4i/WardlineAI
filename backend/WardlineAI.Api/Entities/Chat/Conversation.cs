namespace WardlineAI.Api.Entities.Chat;

public class Conversation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? Title { get; set; }

    // The persona this conversation is held with; each mode resumes its own.
    public UserMode? Mode { get; set; }

    // Rolling summary of the messages older than the history window, encrypted
    // with IEncryptionService: it is made of what the person said, so it is as
    // sensitive as the messages themselves. SummaryUpTo is the CreatedAt of the
    // last message folded into it (ConversationSummaryService).
    public byte[]? EncryptedSummary { get; set; }

    // The pre-encryption column. Writes never set it any more; kept nullable
    // until ChatContentBackfill has moved existing rows, then dropped by a
    // later migration.
    public string? Summary { get; set; }

    public DateTimeOffset? SummaryUpTo { get; set; }

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
    public ICollection<Message> Messages { get; set; } = [];
}
