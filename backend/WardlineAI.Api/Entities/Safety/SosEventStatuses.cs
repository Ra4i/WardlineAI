namespace WardlineAI.Api.Entities.Safety;

// The event's own lifecycle. One value exists today — nothing in TASK-024 or
// TASK-025 asks for marking an SOS event resolved — but the column and
// ResolvedAt are already shaped for it, and a wire-spelled constant is what
// keeps a later feature from inventing a second string for the same fact.
public static class SosEventStatuses
{
    public const string Triggered = "triggered";
}

// Delivery status of the notification path — the sos_events.delivery_status
// TASK-025 asks for, tracked here as one aggregate per event across every
// designated trusted contact.
public static class SosNotificationStatuses
{
    // No trusted contact existed to notify. Distinct from Failed: nothing was
    // attempted, and nothing should read as a delivery problem.
    public const string NotApplicable = "not_applicable";

    // The row exists and a contact does; SosNotificationWorker has not
    // finished yet.
    public const string Pending = "pending";

    // At least one designated contact was reached, on at least one channel.
    public const string Sent = "sent";

    // Every contact, every channel, every retry was exhausted.
    public const string Failed = "failed";
}

// Where a triggered sos_events row actually came from. Left null for an
// ordinary press of the SOS button — that has always been the implicit,
// unlabelled case, and relabelling it now would touch every existing row and
// every test that creates one for no benefit. Only a source other than the
// button itself ever sets this, so a value here always means "not a person
// pressing SOS" — currently just Safe Mode's own inactivity sweep, which
// reuses this same table and the same tracked-delivery path (see
// SafeModeAlertService) rather than inventing a second one.
public static class SosEventSources
{
    public const string SafeModeInactivity = "safe_mode_inactivity";
}
