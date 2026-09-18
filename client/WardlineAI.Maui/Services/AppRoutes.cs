namespace WardlineAI.Maui.Services;

// The map of the app: every route it can navigate to, in one place.
//
// Shell routes are strings, so keeping them here rather than inline at call
// sites is what makes "each mode has its own tab set", "every route the shell
// declares is registered" and "an unknown route is refused" testable at all.
// Nothing in this file touches Microsoft.Maui, so the test project links it in
// as source and runs on plain net10.0 — see WardlineAI.Maui.Tests.csproj.
//
// Routes come in two shapes, and the difference is the whole navigation model:
//
//   Declared routes  live in AppShell.xaml as ShellContent. They are the shell
//                    itself — the two pre-mode screens and each mode's tabs —
//                    and are reached with the absolute "//route" form, which
//                    replaces the stack.
//
//   Detail routes    are handed to Routing.RegisterRoute by RouteRegistrar and
//                    are *pushed* onto whichever tab is showing. That is why
//                    SOS works from any mode at any depth, and why a push
//                    notification will be able to deep-link straight to one.
public static class AppRoutes
{
    // Pre-mode screens. None belongs to a mode: they are what runs before one
    // is known. Disclaimer sits between the other two, matching the order
    // StartupRouter actually checks them in: session first, then acceptance,
    // then mode.
    public const string Startup = "startup";
    public const string Disclaimer = "disclaimer";
    public const string ModeSelection = "mode-selection";

    // The safety-critical one. Pushed, never a tab, so it is reachable from
    // every screen in every mode without first returning home.
    public const string Sos = "sos";

    public const string Settings = "settings";
    public const string Privacy = "privacy";
    public const string RiskAssessment = "risk-assessment";
    public const string ActionPlan = "action-plan";
    public const string DiaryEntry = "diary-entry";
    public const string EducationItem = "education-item";
    public const string TrustedContacts = "trusted-contacts";
    public const string TrustedContactConsent = "trusted-contact-consent";
    public const string SafeMode = "safe-mode";

    // Which screens each mode offers. The three sets are the product
    // requirement, and they differ in membership, not merely in order.
    private static readonly Dictionary<AppMode, IReadOnlyList<Screen>> ModeTabs = new()
    {
        [AppMode.Problem] =
        [
            Screen.Dashboard,
            Screen.Chat,
            Screen.Diary,
            Screen.Progress,
            Screen.Education,
            Screen.Gamification,
        ],
        [AppMode.Parent] =
        [
            Screen.Dashboard,
            Screen.Chat,
            Screen.Guidance,
            Screen.Education,
        ],
        [AppMode.Friend] =
        [
            Screen.Dashboard,
            Screen.Guidance,
            Screen.Education,
            Screen.Chat,
        ],
    };

    // Every screen that can be pushed onto a tab, from anywhere.
    public static IReadOnlyList<string> Detail { get; } =
    [
        Sos,
        Settings,
        Privacy,
        RiskAssessment,
        ActionPlan,
        DiaryEntry,
        EducationItem,
        TrustedContacts,
        TrustedContactConsent,
        SafeMode,
    ];

    // Every route AppShell.xaml is required to declare as a ShellContent.
    public static IReadOnlyList<string> Declared { get; } =
    [
        Startup,
        Disclaimer,
        ModeSelection,
        .. AppModes.All.SelectMany(mode => TabsFor(mode).Select(screen => Tab(mode, screen))),
    ];

    public static IReadOnlyList<string> All { get; } = [.. Declared, .. Detail];

    public static IReadOnlyList<Screen> TabsFor(AppMode mode) =>
        ModeTabs.TryGetValue(mode, out var tabs)
            ? tabs
            : throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode.");

    // A tab's route is its mode plus its screen — "problem-chat", "parent-chat".
    // The two are separate screens: same kind, different persona (TASK-018 vs
    // TASK-020), and Shell needs a distinct route per ShellContent regardless.
    public static string Tab(AppMode mode, Screen screen) =>
        $"{AppModes.ToWire(mode)}-{Screens.ToSlug(screen)}";

    // Where a mode lands: its dashboard, which is always its first tab.
    public static string For(AppMode mode) => Tab(mode, Screen.Dashboard);

    // Shell's absolute-route form: replaces the navigation stack rather than
    // pushing onto it, so a user cannot back-navigate into mode selection after
    // choosing.
    public static string AbsoluteFor(AppMode mode) => $"//{For(mode)}";

    // The gate in front of every navigation. A route nobody registered would
    // otherwise reach Shell and throw, which on Android is a crash — see
    // AppNavigator.
    public static bool IsKnown(string? route) => All.Contains(Normalise(route), StringComparer.Ordinal);

    // Strips the "//" of an absolute route and any "?id=..." a deep link
    // carries, leaving the part that has to match a registration.
    public static string Normalise(string? route)
    {
        if (string.IsNullOrWhiteSpace(route))
        {
            return string.Empty;
        }

        var path = route.Trim();

        var query = path.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
        {
            path = path[..query];
        }

        return path.TrimStart('/');
    }

    // Which of <paramref name="required"/> the given routes fail to cover.
    // Returned rather than thrown so callers can name the offenders in their own
    // words, and so the shape of the check is unit-testable even though the two
    // real callers — RouteRegistrar's table and the Shell walk — need a device.
    public static IReadOnlyList<string> MissingFrom(
        IEnumerable<string> actual, IEnumerable<string> required)
    {
        var present = new HashSet<string>(actual, StringComparer.Ordinal);

        return [.. required.Where(route => !present.Contains(route))];
    }
}
