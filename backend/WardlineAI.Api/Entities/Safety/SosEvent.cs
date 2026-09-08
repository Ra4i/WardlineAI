namespace WardlineAI.Api.Entities.Safety;

public class SosEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Status { get; set; } = null!;
    public string? Details { get; set; }
    public DateTimeOffset TriggeredAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    // TASK-024/025: whether a trusted contact was ever asked to be notified,
    // and what became of it. Null covers rows written before this column
    // existed; SosEventsController always sets one of NotApplicable or
    // Pending the moment the row is created, so every new row has an
    // opinion — see SosNotificationStatuses.
    public string? NotificationStatus { get; set; }

    // Every send attempt across every designated contact, for this event —
    // not per contact, since one aggregate status per event is what the
    // audit trail needs (see TASK-024's "whether a trusted contact was
    // notified"), and per-contact detail would be a second feature nobody
    // asked for.
    public int NotificationAttempts { get; set; }

    public User User { get; set; } = null!;
}
