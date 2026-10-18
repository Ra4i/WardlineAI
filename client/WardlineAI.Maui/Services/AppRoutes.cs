namespace WardlineAI.Maui.Services;

public static class AppRoutes
{
    public const string Startup = "startup";
    public const string Disclaimer = "disclaimer";
    public const string ModeSelection = "mode-selection";

    public const string Sos = "sos";

    public const string Settings = "settings";
    public const string Privacy = "privacy";
    public const string RiskAssessment = "risk-assessment";
    public const string ActionPlan = "action-plan";
    public const string EducationItem = "education-item";
    public const string Substance = "substance";
    public const string TrustedContacts = "trusted-contacts";
    public const string TrustedContactConsent = "trusted-contact-consent";
    public const string SafeMode = "safe-mode";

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

    public static IReadOnlyList<string> Detail { get; } =
    [
        Sos,
        Settings,
        Privacy,
        RiskAssessment,
        ActionPlan,
        EducationItem,
        Substance,
        TrustedContacts,
        TrustedContactConsent,
        SafeMode,
    ];

    // The detail page of one A–Z entry; the slug is URL-escaped.
    public static string SubstanceFor(string slug) => $"{Substance}?slug={Uri.EscapeDataString(slug)}";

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

    public static string Tab(AppMode mode, Screen screen) =>
        $"{AppModes.ToWire(mode)}-{Screens.ToSlug(screen)}";

    public static string For(AppMode mode) => Tab(mode, Screen.Dashboard);

    public static string AbsoluteFor(AppMode mode) => $"//{For(mode)}";

    public static bool IsKnown(string? route) => All.Contains(Normalise(route), StringComparer.Ordinal);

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

    public static IReadOnlyList<string> MissingFrom(
        IEnumerable<string> actual, IEnumerable<string> required)
    {
        var present = new HashSet<string>(actual, StringComparer.Ordinal);

        return [.. required.Where(route => !present.Contains(route))];
    }
}
