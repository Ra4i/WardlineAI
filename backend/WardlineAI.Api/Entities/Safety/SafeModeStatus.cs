namespace WardlineAI.Api.Entities.Safety;

// Whether Safe Mode is on for a user, and the one setting that governs it: how
// long they may go quiet before the inactivity alert fires. One row per user,
// created the first time they ever turn Safe Mode on and updated in place
// after that — see WardlineDbContext's unique index on UserId.
public class SafeModeStatus
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public bool IsActive { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }

    // How long without a location update counts as "gone quiet". Set by the
    // user, not a product default, because what is normal for one person's day
    // is a false alarm for another's.
    public int InactivityThresholdMinutes { get; set; }

    // The clock the inactivity sweep reads. A location update is the only
    // thing that advances it — see SafeModeController.PostLocation — so
    // turning Safe Mode on with nobody watching the screen still counts as
    // activity until the first update is due.
    public DateTimeOffset? LastActivityAt { get; set; }

    // Set the moment an inactivity alert is sent, and cleared the moment
    // activity resumes. Its only job is making sure one breach produces
    // exactly one alert rather than one per sweep until someone notices.
    public DateTimeOffset? LastAlertSentAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;

    public ICollection<SafeModeContact> DesignatedContacts { get; set; } = [];
}
