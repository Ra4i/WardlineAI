namespace WardlineAI.Api.Entities.Safety;

public class SosEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Status { get; set; } = null!;
    public string? Details { get; set; }
    public DateTimeOffset TriggeredAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    public string? NotificationStatus { get; set; }

    public int NotificationAttempts { get; set; }

    public User User { get; set; } = null!;
}
