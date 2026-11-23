namespace WardlineAI.Api.Entities.Safety;

public static class SafeModeNotices
{
    // The last designated contact was deleted, so Safe Mode was turned off.
    public const string ContactsRemoved = "contacts_removed";
}

public class SafeModeStatus
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public bool IsActive { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }

    public int InactivityThresholdMinutes { get; set; }

    public DateTimeOffset? LastActivityAt { get; set; }

    public DateTimeOffset? LastAlertSentAt { get; set; }

    // Set when the server turned Safe Mode off on the person's behalf (the last
    // designated contact was deleted). Shown once on the next status load, then
    // dismissed by the app; cleared when Safe Mode is turned on again.
    public string? PendingNotice { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;

    public ICollection<SafeModeContact> DesignatedContacts { get; set; } = [];

    // Everything "off" means: the flag, the window and the last alert. The stored
    // location is a separate row and is deleted by the caller.
    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        ActivatedAt = null;
        LastActivityAt = null;
        LastAlertSentAt = null;
        UpdatedAt = now;
    }
}
