namespace WardlineAI.Maui.Services.Dashboard;

using ActionPlanModel = WardlineAI.Maui.Services.ActionPlan.ActionPlan;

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

    // The two cards fed by a real endpoint today: the mode from GET /profile,
    // and the next task from GET /action-plans/current. Everything else is
    // either a link or a card with nothing to show yet.
    private readonly DashboardCard _profile =
        new("Режим", "Настройки", AppRoutes.Settings);

    private readonly DashboardCard _nextStep =
        new("Следваща стъпка", "Отвори плана", AppRoutes.ActionPlan);

    public DashboardPresenter(AppMode mode)
    {
        Mode = mode;

        // The profile card is passed into the list rather than pinned in front
        // of it: it sits first on the parent and friend dashboards but eighth
        // on the problem one, so its position is the mode's decision like every
        // other card's.
        Cards = CardsFor(mode, _profile, _nextStep);

        // Null on a dashboard that has no plan card, which is how the page
        // knows not to fetch a plan it has nowhere to put.
        NextStep = Cards.Contains(_nextStep) ? _nextStep : null;
    }

    public AppMode Mode { get; }

    public IReadOnlyList<DashboardCard> Cards { get; }

    // The plan card, or null where this mode has none.
    public DashboardCard? NextStep { get; }

    public void Loading()
    {
        _profile.Loading();
        NextStep?.Loading();
    }

    // The next thing the user has not ticked off, or nothing to show.
    //
    // A plan the API has not got (no questionnaire finished yet), a plan whose
    // tasks are all done, and a plan call that failed all land in the same
    // place: the card reports no data rather than a number nobody earned. The
    // profile card above it is what carries a connection failure, with a retry.
    public void ShowNextStep(ActionPlanModel? plan)
    {
        if (NextStep is null)
        {
            return;
        }

        var next = plan?.Tasks.FirstOrDefault(task => !task.IsCompleted);

        if (next is null || string.IsNullOrWhiteSpace(next.Title))
        {
            NextStep.Empty();

            return;
        }

        NextStep.Show(next.Title);
    }

    // Takes the mode the API returned rather than the one this page was built
    // for: if the two ever disagree, the card shows what is actually stored.
    public void Show(AppMode stored) => _profile.Show(ModeLabels.For(stored));

    // Only the profile card fails. The quick links need no backend, and
    // disabling them would take the problem dashboard's route to SOS down with
    // the network — see DashboardCard.Link.
    //
    // The plan card is left reporting no data rather than an error of its own:
    // one connection failure on a page should be stated once, next to the one
    // retry that fixes it.
    public void Failed()
    {
        _profile.Failed();
        NextStep?.Empty();
    }

    // The order here is the order on screen, top to bottom.
    private static IReadOnlyList<DashboardCard> CardsFor(
        AppMode mode, DashboardCard profile, DashboardCard nextStep) => mode switch
    {
        // Opens with the two things someone in trouble is most likely to have
        // come for — someone to talk to, and whether they are keeping their
        // streak — and closes with the ones they navigate to deliberately.
        AppMode.Problem =>
        [
            DashboardCard.Link(ScreenLabels.Chat, Open, AppRoutes.Tab(AppMode.Problem, Screen.Chat)),

            // Fed by GET /progress once TASK-016 builds it. Until then the card
            // reports no data — the task id belongs in this comment, not on a
            // user's screen.
            new DashboardCard("Серия дни", "Виж напредъка", AppRoutes.Tab(AppMode.Problem, Screen.Progress))
                .Empty(),

            // The questionnaire's only way in. Without it the route exists but
            // nothing reaches it, and TASK-012's plan has nothing to build on.
            DashboardCard.Link("Оценка на риска", "Започни", AppRoutes.RiskAssessment),

            // Real data: ShowNextStep fills this from GET /action-plans/current.
            nextStep,

            // Fed by GET /gamification/badges once TASK-026 builds it.
            new DashboardCard("Последна значка", "Виж постиженията", AppRoutes.Tab(AppMode.Problem, Screen.Gamification))
                .Empty(),

            DashboardCard.Link(ScreenLabels.Education, Open, AppRoutes.Tab(AppMode.Problem, Screen.Education)),
            DashboardCard.Link(ScreenLabels.Diary, Open, AppRoutes.Tab(AppMode.Problem, Screen.Diary)),

            profile,

            // Redundant with the floating button that TASK-008 put on every
            // screen, and deliberately so: the spec asks for it here too, and a
            // second way to reach crisis help costs nothing.
            DashboardCard.Link(ScreenLabels.Sos, "Спешна помощ", AppRoutes.Sos),
        ],

        AppMode.Parent =>
        [
            profile,

            // TASK-022 and TASK-023 fill these in; until then they report no
            // data, like every other card with nothing to show.
            new DashboardCard("Доверен контакт", "Управлявай", AppRoutes.TrustedContacts)
                .Empty(),
            new DashboardCard("Безопасен режим", "Настрой", AppRoutes.SafeMode)
                .Empty(),

            DashboardCard.Link("Асистент за родители", Open, AppRoutes.Tab(AppMode.Parent, Screen.Chat)),
            DashboardCard.Link(ScreenLabels.Guidance, Open, AppRoutes.Tab(AppMode.Parent, Screen.Guidance)),
        ],

        AppMode.Friend =>
        [
            profile,

            DashboardCard.Link("Как да помогна на приятел", Open, AppRoutes.Tab(AppMode.Friend, Screen.Guidance)),
            DashboardCard.Link(ScreenLabels.Education, Open, AppRoutes.Tab(AppMode.Friend, Screen.Education)),
            DashboardCard.Link("Разговор за подкрепа", Open, AppRoutes.Tab(AppMode.Friend, Screen.Chat)),
        ],

        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };
}
