
namespace WardlineAI.Maui.Services;

public static class RouteRegistrar
{
    public static IReadOnlyDictionary<string, Type> DetailPages { get; } = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        [AppRoutes.Sos] = typeof(SosPage),
        [AppRoutes.Settings] = typeof(SettingsPage),
        [AppRoutes.Login] = typeof(LoginPage),
        [AppRoutes.SaveAccount] = typeof(SaveAccountPage),
        [AppRoutes.Privacy] = typeof(PrivacyPage),
        [AppRoutes.RiskAssessment] = typeof(RiskAssessmentPage),
        [AppRoutes.ActionPlan] = typeof(ActionPlanPage),
        [AppRoutes.EducationItem] = typeof(EducationItemPage),
        [AppRoutes.Substance] = typeof(SubstancePage),
        [AppRoutes.TrustedContacts] = typeof(TrustedContactsPage),
        [AppRoutes.TrustedContactConsent] = typeof(TrustedContactConsentPage),
        [AppRoutes.PeerChat] = typeof(PeerChatPage),
    };

    public static void RegisterAll()
    {
        Refuse(AppRoutes.MissingFrom(DetailPages.Keys, AppRoutes.Detail), "have no page in RouteRegistrar");

        foreach (var (route, page) in DetailPages)
        {
            Routing.RegisterRoute(route, page);
        }
    }

    public static void EnsureShellDeclares(Shell shell)
    {
        var declared = shell.Items
            .SelectMany(item => item.Items)
            .SelectMany(section => section.Items)
            .Select(content => content.Route);

        Refuse(AppRoutes.MissingFrom(declared, AppRoutes.Declared), "are not declared in AppShell.xaml");
    }

    private static void Refuse(IReadOnlyList<string> missing, string complaint)
    {
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"These routes {complaint}: {string.Join(", ", missing)}.");
        }
    }
}
