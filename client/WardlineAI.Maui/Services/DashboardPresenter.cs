namespace WardlineAI.Maui.Services;

// What each mode's dashboard is made of, and what a load or a failure does to
// it. The three dashboard pages differ only in the AppMode they hand this, so
// the card sets live here where a test can read them without a device.
//
// Every route a card points at comes from AppRoutes, and DashboardTests asserts
// that each one is a route the shell actually knows — a dashboard full of dead
// buttons is the easiest way to break the navigation skeleton by accident.
public sealed class DashboardPresenter
{
    private const string Open = "Отвори";

    // The only card fed by a real endpoint today. Everything else is either a
    // link or an honest placeholder.
    private readonly DashboardCard _profile =
        new("Режим", "Настройки", AppRoutes.Settings);

    public DashboardPresenter(AppMode mode)
    {
        Mode = mode;

        // First, so a failed load is the first thing on screen rather than
        // something the user has to scroll to find.
        Cards = [_profile, .. CardsFor(mode)];
    }

    public AppMode Mode { get; }

    public IReadOnlyList<DashboardCard> Cards { get; }

    public void Loading() => _profile.Loading();

    // Takes the mode the API returned rather than the one this page was built
    // for: if the two ever disagree, the card shows what is actually stored.
    public void Show(AppMode stored) => _profile.Show(ModeLabels.For(stored));

    // Only the profile card fails. The quick links need no backend, and
    // disabling them would take the problem dashboard's route to SOS down with
    // the network — see DashboardCard.Link.
    public void Failed() => _profile.Failed();

    private static IReadOnlyList<DashboardCard> CardsFor(AppMode mode) => mode switch
    {
        AppMode.Problem =>
        [
            new DashboardCard("Серия дни", "Виж напредъка", AppRoutes.Tab(AppMode.Problem, Screen.Progress))
                .Awaiting("TASK-016"),
            new DashboardCard("Следваща стъпка", "Отвори плана", AppRoutes.ActionPlan)
                .Awaiting("TASK-013"),
            new DashboardCard("Последна значка", "Виж постиженията", AppRoutes.Tab(AppMode.Problem, Screen.Gamification))
                .Awaiting("TASK-026"),

            // The questionnaire's only way in. Without it the route exists but
            // nothing reaches it, and TASK-012's plan has nothing to build on.
            DashboardCard.Link("Оценка на риска", "Започни", AppRoutes.RiskAssessment),

            DashboardCard.Link(ScreenLabels.Chat, Open, AppRoutes.Tab(AppMode.Problem, Screen.Chat)),
            DashboardCard.Link(ScreenLabels.Diary, Open, AppRoutes.Tab(AppMode.Problem, Screen.Diary)),
            DashboardCard.Link(ScreenLabels.Education, Open, AppRoutes.Tab(AppMode.Problem, Screen.Education)),

            // Redundant with the floating button that TASK-008 put on every
            // screen, and deliberately so: the spec asks for it here too, and a
            // second way to reach crisis help costs nothing.
            DashboardCard.Link(ScreenLabels.Sos, "Спешна помощ", AppRoutes.Sos),
        ],

        AppMode.Parent =>
        [
            new DashboardCard("Доверен контакт", "Управлявай", AppRoutes.TrustedContacts)
                .Awaiting("TASK-022"),
            new DashboardCard("Безопасен режим", "Настрой", AppRoutes.SafeMode)
                .Awaiting("TASK-023"),

            DashboardCard.Link("Асистент за родители", Open, AppRoutes.Tab(AppMode.Parent, Screen.Chat)),
            DashboardCard.Link(ScreenLabels.Guidance, Open, AppRoutes.Tab(AppMode.Parent, Screen.Guidance)),
        ],

        AppMode.Friend =>
        [
            DashboardCard.Link("Как да помогна на приятел", Open, AppRoutes.Tab(AppMode.Friend, Screen.Guidance)),
            DashboardCard.Link(ScreenLabels.Education, Open, AppRoutes.Tab(AppMode.Friend, Screen.Education)),
            DashboardCard.Link("Разговор за подкрепа", Open, AppRoutes.Tab(AppMode.Friend, Screen.Chat)),
        ],

        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };
}
