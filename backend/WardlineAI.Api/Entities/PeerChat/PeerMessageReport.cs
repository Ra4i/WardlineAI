namespace WardlineAI.Api.Entities.PeerChat;

// Keyed by (message, reporter), so a person can report a message once and the
// database, not just the code, refuses a second report.
public class PeerMessageReport
{
    public long MessageId { get; set; }

    public Guid ReporterId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public PeerMessage Message { get; set; } = null!;

    public User Reporter { get; set; } = null!;
}
