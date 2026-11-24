namespace WardlineAI.Maui.Services.Dashboard;

using WardlineAI.Maui.Services.Chat;
using WardlineAI.Maui.Services.Gamification;
using WardlineAI.Maui.Services.PeerChat;
using WardlineAI.Maui.Services.Progress;
using ActionPlanModel = WardlineAI.Maui.Services.ActionPlan.ActionPlan;
using RiskPredictionsModel = WardlineAI.Maui.Services.RiskPrediction.RiskPredictions;

public sealed class DashboardPresenter
{
    private const string Open = "Отвори";

    // What the "Помощ сега" card says under its title: where help is, in a line.
    public const string HelpNowLine = "При опасност звънни на 112. Тук са и доверените ти контакти.";

    private readonly DashboardCard _profile =
        new("Режим", "Настройки", AppRoutes.Settings);

    private readonly DashboardCard _nextStep =
        new("Следваща стъпка", "Отвори плана", AppRoutes.ActionPlan) { EmptyActionLabel = "Започни плана" };

    private readonly DashboardCard _streak =
        new("Серия дни", "Виж напредъка", AppRoutes.Tab(AppMode.Problem, Screen.Progress));

    private readonly DashboardCard _riskPrediction =
        new("Прогноза за риск", "Виж дневника", AppRoutes.Tab(AppMode.Problem, Screen.Diary));

    private readonly DashboardCard _latestBadge =
        new("Последна значка", "Виж постиженията", AppRoutes.Tab(AppMode.Problem, Screen.Gamification))
        {
            HasAction = AppFeatures.GamificationEnabled,
        };

    // The parent dashboard's card for the parents' chat. Kept so it can be
    // dropped when the server has the chat switched off.
    private readonly DashboardCard _peerChat =
        DashboardCard.Link(PeerChatLabels.Title, Open, AppRoutes.PeerChat);

    private IReadOnlyList<DashboardCard> _allCards;

    private bool _peerChatEnabled = true;

    public DashboardPresenter(AppMode mode)
    {
        Mode = mode;

        _peerChat.Show(PeerChatLabels.CardLine);

        _allCards = CardsFor(mode, _profile, _nextStep, _streak, _riskPrediction, _latestBadge, _peerChat);

        NextStep = _allCards.Contains(_nextStep) ? _nextStep : null;
        Streak = _allCards.Contains(_streak) ? _streak : null;
        RiskPrediction = _allCards.Contains(_riskPrediction) ? _riskPrediction : null;
        LatestBadge = _allCards.Contains(_latestBadge) ? _latestBadge : null;
    }

    public AppMode Mode { get; }

    // Without the parents' chat card when the server says it is off.
    public IReadOnlyList<DashboardCard> Cards =>
        _peerChatEnabled ? _allCards : [.. _allCards.Where(card => card != _peerChat)];

    // From GET /profile. False hides the card; true (the default, and what an
    // older server implies) shows it on the parent dashboard.
    public void ApplyPeerChatAvailability(bool enabled) => _peerChatEnabled = enabled;

    public DashboardCard? NextStep { get; }

    public DashboardCard? Streak { get; }

    public DashboardCard? RiskPrediction { get; }

    public DashboardCard? LatestBadge { get; }

    // The one card a dashboard leads with; null when it has none.
    public DashboardCard? Primary => Mode switch
    {
        AppMode.Problem => NextStep,
        AppMode.Parent => Cards.FirstOrDefault(card => card.ActionRoute == AppRoutes.Tab(AppMode.Parent, Screen.Chat)),
        _ => null,
    };

    // Cards in the order they are drawn: a failed card first, so its retry is
    // not buried, then the dashboard's own priority. Cards is left as specified.
    public IReadOnlyList<DashboardCard> DisplayOrder
    {
        get
        {
            var priority = DisplayPriority(Mode);

            return
            [
                .. Cards
                    .OrderBy(card => card.CanRetry ? 0 : 1)
                    .ThenBy(card => priority.IndexOf(card.Title) is var rank and >= 0 ? rank : priority.Count),
            ];
        }
    }

    public void Loading()
    {
        _profile.Loading();
        NextStep?.Loading();
        Streak?.Loading();
        RiskPrediction?.Loading();
        LatestBadge?.Loading();
    }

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

    public void Show(AppMode stored) => _profile.Show(ModeLabels.For(stored));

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

    public void Failed()
    {
        _profile.Failed();
        NextStep?.Empty();
        Streak?.Empty();
        RiskPrediction?.Empty();
        LatestBadge?.Empty();
    }

    private static List<string> DisplayPriority(AppMode mode) => mode switch
    {
        AppMode.Problem =>
        [
            "Следваща стъпка", "Серия дни", "Прогноза за риск", "Последна значка",
            ScreenLabels.Chat, ScreenLabels.Diary, ScreenLabels.Education,
            "Оценка на риска", "Режим", ScreenLabels.Sos,
        ],
        AppMode.Parent => [ChatLabels.ParentTitle, "Помощ сега", PeerChatLabels.Title, "Режим"],
        _ => [],
    };

    private static IReadOnlyList<DashboardCard> CardsFor(
        AppMode mode,
        DashboardCard profile,
        DashboardCard nextStep,
        DashboardCard streak,
        DashboardCard riskPrediction,
        DashboardCard latestBadge,
        DashboardCard peerChat) => mode switch
    {
        AppMode.Problem =>
        [
            DashboardCard.Link(ScreenLabels.Chat, Open, AppRoutes.Tab(AppMode.Problem, Screen.Chat)),

            streak,

            riskPrediction,

            DashboardCard.Link("Оценка на риска", "Започни", AppRoutes.RiskAssessment),

            nextStep,

            latestBadge,

            DashboardCard.Link(ScreenLabels.Education, Open, AppRoutes.Tab(AppMode.Problem, Screen.Education)),
            DashboardCard.Link(ScreenLabels.Diary, Open, AppRoutes.Tab(AppMode.Problem, Screen.Diary)),

            profile,

            DashboardCard.Link(ScreenLabels.Sos, "Спешна помощ", AppRoutes.Sos),
        ],

        AppMode.Parent =>
        [
            profile,

            // Trusted contacts are no longer a card here: they are reached from
            // "Помощ сега" ("Добави контакт" / "Управлявай контактите") and from Settings.
            peerChat,
            new DashboardCard("Помощ сега", Open, AppRoutes.Sos)
                .Show(HelpNowLine),

            DashboardCard.Link(ChatLabels.ParentTitle, Open, AppRoutes.Tab(AppMode.Parent, Screen.Chat)),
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
