namespace WardlineAI.Maui.Services.Safety;

// The rule TASK-022 asks for in plain language: the consent screen must
// appear before a person's first trusted contact is ever saved.
//
// Pulled out of TrustedContactsPage as its own pure function, the same
// reasoning PickerGuard uses for the settings screen's re-entrancy checks — a
// rule this small should be checkable without a device rather than only by
// clicking through the app.
public static class TrustedContactsFlow
{
    // Where "add a contact" must go before it can reach the form: the consent
    // screen, if it has never been shown and accepted, or null to proceed
    // straight to the form.
    public static string? RouteBeforeAdding(bool hasConsented) =>
        hasConsented ? null : AppRoutes.TrustedContactConsent;
}
