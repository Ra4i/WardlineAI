
namespace WardlineAI.Maui.Services;

using DiaryEntryPageView = WardlineAI.Maui.Pages.DiaryEntryPage;

// Wires AppRoutes to the pages that serve them, and refuses to let the app
// start if the two have drifted apart.
//
// The two checks below are startup assertions rather than unit tests on
// purpose: the mapping they verify is made of Microsoft.Maui types, which the
// net10.0 test project deliberately cannot reference. Their *shape* is unit
// tested through AppRoutes.MissingFrom; what they add is that a route added to
// the catalog and forgotten here fails loudly on first launch, naming itself,
// instead of failing as a dead button someone finds in QA.
public static class RouteRegistrar
{
    // Detail screens: pushed onto whichever tab is showing, which is what makes
    // them reachable from any mode at any depth — and what will let a push
    // notification deep-link straight to one.
    public static IReadOnlyDictionary<string, Type> DetailPages { get; } = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        [AppRoutes.Sos] = typeof(SosPage),
        [AppRoutes.Settings] = typeof(SettingsPage),
        [AppRoutes.Privacy] = typeof(PrivacyPage),
        [AppRoutes.RiskAssessment] = typeof(RiskAssessmentPage),
        [AppRoutes.ActionPlan] = typeof(ActionPlanPage),
        [AppRoutes.DiaryEntry] = typeof(DiaryEntryPageView),
        [AppRoutes.EducationItem] = typeof(EducationItemPage),
        [AppRoutes.TrustedContacts] = typeof(TrustedContactsPage),
        [AppRoutes.TrustedContactConsent] = typeof(TrustedContactConsentPage),
        [AppRoutes.SafeMode] = typeof(SafeModePage),
    };

    public static void RegisterAll()
    {
        Refuse(AppRoutes.MissingFrom(DetailPages.Keys, AppRoutes.Detail), "have no page in RouteRegistrar");

        // Routes the shell declares in XAML are already in Shell's routing
        // table; registering them again throws a duplicate-route error.
        foreach (var (route, page) in DetailPages)
        {
            Routing.RegisterRoute(route, page);
        }
    }

    // The other half: every route AppRoutes says the shell declares really is a
    // ShellContent in AppShell.xaml. Without this, adding a tab to the catalog
    // and not to the XAML produces a route that resolves to nothing.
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
