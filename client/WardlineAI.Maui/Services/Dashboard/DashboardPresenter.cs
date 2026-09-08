namespace WardlineAI.Maui.Services.Dashboard;

using WardlineAI.Maui.Services.Chat;
using WardlineAI.Maui.Services.Gamification;
using WardlineAI.Maui.Services.Progress;
using ActionPlanModel = WardlineAI.Maui.Services.ActionPlan.ActionPlan;
using RiskPredictionsModel = WardlineAI.Maui.Services.RiskPrediction.RiskPredictions;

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

    // Fed by GET /progress now that TASK-016 exists — see ShowStreak. Problem
    // mode only, like NextStep: a streak is meaningless without the diary that
    // measures it.
    private readonly DashboardCard _streak =
        new("Серия дни", "Виж напредъка", AppRoutes.Tab(AppMode.Problem, Screen.Progress));

    // Fed by GET /risk-predictions now that TASK-021 exists. Problem mode
    // only, like Streak: a forecast drawn from diary, chat and task history
    // is meaningless for a mode with no diary of its own. Titled and routed
    // to the diary tab deliberately — see ShowRiskPrediction — so what it
    // shows reads as a pattern noticed in someone's own history, not as
    // something a chat turn just said.
    private readonly DashboardCard _riskPrediction =
        new("Прогноза за риск", "Виж дневника", AppRoutes.Tab(AppMode.Problem, Screen.Diary));

    // Fed by GET /gamification/badges now that TASK-026 exists. Problem mode
    // only, like the others above: points and badges are earned through the
    // diary, tasks and questionnaire that only this mode's dashboard offers.
    private readonly DashboardCard _latestBadge =
        new("Последна значка", "Виж постиженията", AppRoutes.Tab(AppMode.Problem, Screen.Gamification));

    public DashboardPresenter(AppMode mode)
    {
        Mode = mode;

        // The profile card is passed into the list rather than pinned in front
        // of it: it sits first on the parent and friend dashboards but eighth
        // on the problem one, so its position is the mode's decision like every
        // other card's.
        Cards = CardsFor(mode, _profile, _nextStep, _streak, _riskPrediction, _latestBadge);

        // Null on a dashboard that has no plan card, which is how the page
        // knows not to fetch a plan it has nowhere to put.
        NextStep = Cards.Contains(_nextStep) ? _nextStep : null;
        Streak = Cards.Contains(_streak) ? _streak : null;
        RiskPrediction = Cards.Contains(_riskPrediction) ? _riskPrediction : null;
        LatestBadge = Cards.Contains(_latestBadge) ? _latestBadge : null;
    }

    public AppMode Mode { get; }

    public IReadOnlyList<DashboardCard> Cards { get; }

    // The plan card, or null where this mode has none.
    public DashboardCard? NextStep { get; }

    // The streak card, or null where this mode has none.
    public DashboardCard? Streak { get; }

    // The risk-prediction card, or null where this mode has none.
    public DashboardCard? RiskPrediction { get; }

    // The badge card, or null where this mode has none.
    public DashboardCard? LatestBadge { get; }

    public void Loading()
    {
        _profile.Loading();
        NextStep?.Loading();
        Streak?.Loading();
        RiskPrediction?.Loading();
        LatestBadge?.Loading();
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

    // The current substance-free streak, computed by the page from GET
    // /progress — see ProgressCalculations.StreakDays, which this presenter
    // does not depend on directly so it stays free of that feature's DTOs.
    //
    // Null means "no progress history yet", the same ordinary state a
    // brand-new account's plan card reports, not an error of its own.
    public void ShowStreak(int? days)
    {
        if (Streak is null)
        {
            return;
        }

        if (days is null)
        {
            Streak.Empty();

            return;
        }

        Streak.Show(ProgressLabels.StreakValue(days.Value));
    }

    // The strongest pattern-based forecast, from GET /risk-predictions.
    //
    // Not enough diary and a diary with nothing correlated in it land in the
    // same empty state — the same "no data" treatment ShowStreak gives a
    // brand-new account, since to the person reading the card both mean
    // "nothing to show yet". Distinguishing them in words is the diary
    // screen's job, not a dashboard tile's.
    public void ShowRiskPrediction(RiskPredictionsModel? predictions)
    {
        if (RiskPrediction is null)
        {
            return;
        }

        var strongest = predictions?.Status == RiskPredictionStatuses.Ok
            ? predictions.Predictions.FirstOrDefault()
            : null;

        if (strongest is null)
        {
            RiskPrediction.Empty();

            return;
        }

        RiskPrediction.Show(strongest.Statement);
    }

    // Takes the mode the API returned rather than the one this page was built
    // for: if the two ever disagree, the card shows what is actually stored.
    public void Show(AppMode stored) => _profile.Show(ModeLabels.For(stored));

    // The most recently awarded badge, from GET /gamification/badges — that
    // endpoint's own ordering, so the first element is always the newest.
    //
    // No badges yet is an ordinary state for any account that has not
    // completed a task, a diary entry or the questionnaire — the same
    // "nothing to show yet" every other card on this dashboard reports for a
    // fresh account, not a feature that is missing.
    public void ShowLatestBadge(IReadOnlyList<BadgeAward> badges)
    {
        if (LatestBadge is null)
        {
            return;
        }

        if (badges.Count == 0)
        {
            LatestBadge.Empty();

            return;
        }

        LatestBadge.Show(badges[0].Name);
    }

    // Only the profile card fails. The quick links need no backend, and
    // disabling them would take the problem dashboard's route to SOS down with
    // the network — see DashboardCard.Link.
    //
    // The plan and streak cards are left reporting no data rather than an
    // error of their own: one connection failure on a page should be stated
    // once, next to the one retry that fixes it.
    public void Failed()
    {
        _profile.Failed();
        NextStep?.Empty();
        Streak?.Empty();
        RiskPrediction?.Empty();
        LatestBadge?.Empty();
    }

    // The order here is the order on screen, top to bottom.
    private static IReadOnlyList<DashboardCard> CardsFor(
        AppMode mode,
        DashboardCard profile,
        DashboardCard nextStep,
        DashboardCard streak,
        DashboardCard riskPrediction,
        DashboardCard latestBadge) => mode switch
    {
        // Opens with the two things someone in trouble is most likely to have
        // come for — someone to talk to, and whether they are keeping their
        // streak — and closes with the ones they navigate to deliberately.
        AppMode.Problem =>
        [
            DashboardCard.Link(ScreenLabels.Chat, Open, AppRoutes.Tab(AppMode.Problem, Screen.Chat)),

            // Real data: ShowStreak fills this from GET /progress.
            streak,

            // Real data: ShowRiskPrediction fills this from GET
            // /risk-predictions — a pattern noticed in someone's own diary,
            // chat and task history, not a live chat reply. Routed to the
            // diary tab rather than anywhere in chat, which is the whole
            // point of the distinction TASK-021 asks this card to keep.
            riskPrediction,

            // The questionnaire's only way in. Without it the route exists but
            // nothing reaches it, and TASK-012's plan has nothing to build on.
            DashboardCard.Link("Оценка на риска", "Започни", AppRoutes.RiskAssessment),

            // Real data: ShowNextStep fills this from GET /action-plans/current.
            nextStep,

            // Real data: ShowLatestBadge fills this from GET /gamification/badges.
            latestBadge,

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

            DashboardCard.Link(ChatLabels.ParentTitle, Open, AppRoutes.Tab(AppMode.Parent, Screen.Chat)),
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
