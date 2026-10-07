namespace WardlineAI.Maui.Services.Safety;

public static class TrustedContactsFlow
{
    public static string? RouteBeforeAdding(bool hasConsented) =>
        hasConsented ? null : AppRoutes.TrustedContactConsent;
}
