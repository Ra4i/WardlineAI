namespace WardlineAI.Maui.Services.Safety;

// What the Safe Mode screen says, as a pure function of what happened, so it is
// the same Bulgarian wording wherever it is shown and can be tested without a UI.
public static class SafeModeMessages
{
    public const string ContactsRemovedNotice = "contacts_removed";

    // The message for a failed turn-on or settings change. The server text is
    // English and is never shown.
    public static string ForFailure(Exception failure) =>
        failure is SafeModeNeedsContactException
            ? SafetyLabels.SafeModeNeedsContact
            : SafetyLabels.SafeModeActionFailed;

    // The one-time notice carried by a status, or null when there is none.
    public static string? ForNotice(SafeModeStatus status) =>
        status.Notice == ContactsRemovedNotice ? SafetyLabels.SafeModeContactsRemoved : null;
}
