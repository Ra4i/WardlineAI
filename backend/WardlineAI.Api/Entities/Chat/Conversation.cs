namespace WardlineAI.Api.Entities.Chat;

public class Conversation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? Title { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Where the guided companion chat left off — an id from the AI service's
    // own flow data (see app/chat_flow.py), opaque to this backend. Null
    // until the first turn is sent; the AI service treats a null or unknown
    // id as "start of the flow" rather than an error, so this column never
    // needs to be pre-populated or validated here.
    public string? CurrentNodeId { get; set; }

    public User User { get; set; } = null!;
    public ICollection<Message> Messages { get; set; } = [];
}
