namespace WardlineAI.Api.Entities.Safety;

public class SafeModeContact
{
    public Guid Id { get; set; }
    public Guid SafeModeStatusId { get; set; }
    public Guid TrustedContactId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public SafeModeStatus SafeModeStatus { get; set; } = null!;
    public TrustedContact TrustedContact { get; set; } = null!;
}
