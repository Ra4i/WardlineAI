namespace WardlineAI.Api.Entities.Safety;

public class SafeModeStatus
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public bool IsActive { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }

    public int InactivityThresholdMinutes { get; set; }

    public DateTimeOffset? LastActivityAt { get; set; }

    public DateTimeOffset? LastAlertSentAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;

    public ICollection<SafeModeContact> DesignatedContacts { get; set; } = [];
}
