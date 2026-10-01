namespace WardlineAI.Maui.Services.Safety;

// What to tell the user about the trusted-contact alert, from the response the SOS
// trigger already returns. Nothing is shown when no contact is involved or the
// state is not known to be good news; the backend is the source of truth.
public static class SosAlertStatus
{
    // Wire values of SosNotificationStatuses in the backend.
    private const string Pending = "pending";

    public static string? For(SosEventResult? result) => result switch
    {
        null => null,
        { ContactNotified: true } => SafetyLabels.SosContactNotified,
        { NotificationStatus: Pending } => SafetyLabels.SosContactPending,
        _ => null,
    };
}
