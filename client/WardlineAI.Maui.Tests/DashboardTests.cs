
namespace WardlineAI.Maui.Tests;

public class DashboardTests
{
    [Fact]
    public void A_card_starts_loading_and_shows_no_value()
    {
        var card = new DashboardCard("Серия дни", "Виж", AppRoutes.ActionPlan);

        Assert.Equal(CardState.Loading, card.State);

        Assert.Null(card.Value);
        Assert.False(card.CanRetry);
    }

    [Fact]
    public void A_loaded_card_shows_what_it_was_given()
    {
        var card = new DashboardCard("Режим", "Настройки", AppRoutes.Settings).Show("Имам проблем");

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal("Имам проблем", card.Value);
        Assert.False(card.CanRetry);
    }

    [Fact]
    public void A_failed_card_says_so_and_offers_a_retry()
    {
        var card = new DashboardCard("Режим", "Настройки", AppRoutes.Settings).Failed();

        Assert.Equal(CardState.Error, card.State);
        Assert.True(card.CanRetry);

        Assert.False(string.IsNullOrWhiteSpace(card.Value));
    }

    [Fact]
    public void A_retry_after_a_failure_returns_the_card_to_loading_then_loaded()
    {
        var card = new DashboardCard("Режим", "Настройки", AppRoutes.Settings).Failed();

        Assert.Equal(CardState.Loading, card.Loading().State);
        Assert.False(card.CanRetry);
        Assert.Null(card.Value);

        Assert.Equal(CardState.Loaded, card.Show("Аз съм родител").State);
        Assert.Equal("Аз съм родител", card.Value);
    }

    [Fact]
    public void A_card_with_nothing_to_show_says_so_without_naming_a_task()
    {
        var card = new DashboardCard("Серия дни", "Виж", AppRoutes.ActionPlan).Empty();

        Assert.Equal(CardState.Empty, card.State);
        Assert.Equal(DashboardCard.NoDataYet, card.Value);

        Assert.False(card.CanRetry);
        Assert.Equal(AppRoutes.ActionPlan, card.ActionRoute);
    }

    [Fact]
    public void A_link_card_is_ready_without_a_backend_call()
    {
        var card = DashboardCard.Link(ScreenLabels.Sos, "Спешна помощ", AppRoutes.Sos);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Null(card.Value);
        Assert.Equal(AppRoutes.Sos, card.ActionRoute);
    }

    [Fact]
    public void No_card_on_any_dashboard_shows_a_number_it_does_not_have()
    {
        Assert.All(
            AppModes.All
                .SelectMany(mode => new DashboardPresenter(mode).Cards)
                .Where(card => card.State is not CardState.Loaded),
            card => Assert.False(
                double.TryParse(card.Value, out _),
                $"{card.Title} shows \"{card.Value}\", which reads as real data."));
    }

    [Fact]
    public void A_card_with_no_data_shows_the_neutral_empty_state()
    {
        Assert.All(
            AppModes.All
                .SelectMany(mode => new DashboardPresenter(mode).Cards)
                .Where(card => card.State is CardState.Empty),
            card => Assert.Equal(DashboardCard.NoDataYet, card.Value));
    }

    [Fact]
    public void No_card_on_any_dashboard_ever_shows_an_internal_task_id()
    {
        var presenters = AppModes.All.Select(mode => new DashboardPresenter(mode)).ToList();

        foreach (var presenter in presenters)
        {
            presenter.Loading();
            presenter.Failed();
            presenter.ShowNextStep(null);
        }

        Assert.All(
            presenters.SelectMany(presenter => presenter.Cards),
            card => Assert.DoesNotContain("TASK-", card.Value ?? string.Empty, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(AppMode.Problem, new[]
    {
        "Чат", "Серия дни", "Прогноза за риск", "Оценка на риска", "Следваща стъпка", "Последна значка",
        "Обучение", "Дневник", "Режим", "SOS",
    })]
    [InlineData(AppMode.Parent, new[]
    {
        "Режим", "Чат за взаимопомощ", "Помощ сега", "Асистент за родители",
    })]
    [InlineData(AppMode.Friend, new[]
    {
        "Режим", "Как да помогна на приятел", "Обучение", "Разговор за подкрепа",
    })]
    public void A_dashboard_holds_the_cards_the_spec_asks_for(AppMode mode, string[] expected)
    {
        Assert.Equal(expected, new DashboardPresenter(mode).Cards.Select(card => card.Title));
    }

    [Fact]
    public void No_two_dashboards_are_the_same()
    {
        var boards = AppModes.All
            .Select(mode => new DashboardPresenter(mode).Cards.Select(card => card.Title).ToList())
            .ToList();

        Assert.All(
            from a in Enumerable.Range(0, boards.Count)
            from b in Enumerable.Range(a + 1, boards.Count - a - 1)
            select (First: boards[a], Second: boards[b]),
            pair => Assert.False(pair.First.SequenceEqual(pair.Second)));
    }

    [Fact]
    public void A_dashboard_has_no_two_cards_with_the_same_title()
    {
        Assert.All(AppModes.All, mode =>
        {
            var titles = new DashboardPresenter(mode).Cards.Select(card => card.Title).ToList();

            Assert.Equal(titles.Count, titles.Distinct(StringComparer.Ordinal).Count());
        });
    }

    [Fact]
    public void A_mode_outside_the_enum_has_no_dashboard()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DashboardPresenter((AppMode)99));
    }

    [Fact]
    public void Every_card_points_at_a_route_the_shell_knows()
    {
        Assert.All(
            AppModes.All.SelectMany(mode => new DashboardPresenter(mode).Cards),
            card => Assert.True(AppRoutes.IsKnown(card.ActionRoute), $"{card.Title} -> {card.ActionRoute}"));
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_never_links_into_another_modes_tabs(AppMode mode)
    {
        var elsewhere = AppModes.All
            .Where(other => other != mode)
            .SelectMany(other => AppRoutes.TabsFor(other).Select(screen => AppRoutes.Tab(other, screen)))
            .ToHashSet(StringComparer.Ordinal);

        elsewhere.ExceptWith(AppRoutes.TabsFor(mode).Select(screen => AppRoutes.Tab(mode, screen)));

        Assert.All(
            new DashboardPresenter(mode).Cards,
            card => Assert.DoesNotContain(card.ActionRoute, elsewhere));
    }

    [Fact]
    public void Every_card_offers_an_action()
    {
        Assert.All(
            AppModes.All.SelectMany(mode => new DashboardPresenter(mode).Cards),
            card =>
            {
                Assert.False(string.IsNullOrWhiteSpace(card.Title));
                Assert.False(string.IsNullOrWhiteSpace(card.ActionLabel));
            });
    }

    [Fact]
    public void A_dashboard_shows_the_mode_the_api_returned_not_the_one_it_assumed()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Loading();
        presenter.Show(AppMode.Parent);

        Assert.Equal(ModeLabels.Parent, ProfileCard(presenter).Value);
    }

    [Fact]
    public void A_failed_load_leaves_every_quick_link_working()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Loading();
        presenter.Failed();

        var failed = presenter.Cards.Where(card => card.State is CardState.Error).ToList();

        Assert.Single(failed);
        Assert.True(failed[0].CanRetry);

        Assert.All(
            presenter.Cards.Except(failed),
            card => Assert.False(card.CanRetry));

        Assert.Contains(presenter.Cards, card => card.ActionRoute == AppRoutes.Sos && !card.CanRetry);
    }

    [Fact]
    public void A_failure_does_not_turn_an_empty_card_into_an_error()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Failed();

        Assert.Equal(4, presenter.Cards.Count(card => card.State is CardState.Empty));

        var failed = Assert.Single(presenter.Cards, card => card.State is CardState.Error);
        Assert.True(failed.CanRetry);
    }

    [Fact]
    public void Retrying_after_a_failure_recovers_the_dashboard()
    {
        var presenter = new DashboardPresenter(AppMode.Friend);

        presenter.Loading();
        presenter.Failed();
        presenter.Loading();
        presenter.Show(AppMode.Friend);

        Assert.Equal(ModeLabels.Friend, ProfileCard(presenter).Value);
        Assert.DoesNotContain(presenter.Cards, card => card.State is CardState.Error);
    }

    [Fact]
    public void The_next_step_card_shows_the_first_unfinished_task()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(PlanOf(
            ("Говори с един човек днес", true),
            ("Раздвижи се 20 минути", false),
            ("Запиши три реда в дневника", false)));

        var card = NextStepCard(presenter);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal("Раздвижи се 20 минути", card.Value);
    }

    [Fact]
    public void No_plan_yet_leaves_the_next_step_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(null);

        var card = NextStepCard(presenter);

        Assert.Equal(CardState.Empty, card.State);
        Assert.Equal(DashboardCard.NoDataYet, card.Value);
    }

    [Fact]
    public void A_plan_with_everything_done_leaves_the_next_step_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(PlanOf(("Говори с един човек днес", true)));

        Assert.Equal(DashboardCard.NoDataYet, NextStepCard(presenter).Value);
    }

    [Fact]
    public void A_failed_load_leaves_the_next_step_empty_rather_than_stale()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(PlanOf(("Раздвижи се 20 минути", false)));
        Assert.Equal(CardState.Loaded, NextStepCard(presenter).State);

        presenter.Failed();

        Assert.Equal(DashboardCard.NoDataYet, NextStepCard(presenter).Value);
    }

    [Theory]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_without_a_plan_card_asks_for_no_plan(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Null(presenter.NextStep);

        presenter.ShowNextStep(PlanOf(("Раздвижи се 20 минути", false)));

        Assert.DoesNotContain(presenter.Cards, card => card.Title == "Следваща стъпка");
    }

    [Fact]
    public void The_problem_dashboard_has_exactly_one_plan_card()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        Assert.NotNull(presenter.NextStep);
        Assert.Same(presenter.NextStep, NextStepCard(presenter));
    }

    [Fact]
    public void The_streak_card_shows_the_computed_days()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowStreak(5);

        Assert.Equal(CardState.Loaded, StreakCard(presenter).State);
        Assert.Equal(ProgressLabels.StreakValue(5), StreakCard(presenter).Value);
    }

    [Fact]
    public void No_progress_history_leaves_the_streak_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowStreak(null);

        Assert.Equal(CardState.Empty, StreakCard(presenter).State);
        Assert.Equal(DashboardCard.NoDataYet, StreakCard(presenter).Value);
    }

    [Fact]
    public void A_failed_load_leaves_the_streak_empty_rather_than_stale()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowStreak(3);
        Assert.Equal(CardState.Loaded, StreakCard(presenter).State);

        presenter.Failed();

        Assert.Equal(DashboardCard.NoDataYet, StreakCard(presenter).Value);
    }

    [Theory]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_without_a_streak_card_ignores_being_shown_one(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Null(presenter.Streak);

        presenter.ShowStreak(9);

        Assert.DoesNotContain(presenter.Cards, card => card.Title == "Серия дни");
    }

    [Fact]
    public void The_problem_dashboard_has_exactly_one_streak_card()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        Assert.NotNull(presenter.Streak);
        Assert.Same(presenter.Streak, StreakCard(presenter));
    }

    [Fact]
    public void The_risk_prediction_card_shows_the_strongest_forecast()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowRiskPrediction(new RiskPredictions(
            RiskPredictionStatuses.Ok,
            [
                new RiskPredictionItem("weekday_spike", "В петък желанието е по-силно.", "Планирай предварително."),
            ],
            entryCount: 21,
            minimumEntries: 14,
            generatedAt: DateTimeOffset.UtcNow));

        var card = RiskPredictionCard(presenter);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal("В петък желанието е по-силно.", card.Value);
    }

    [Fact]
    public void Not_enough_data_leaves_the_risk_prediction_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowRiskPrediction(new RiskPredictions(
            RiskPredictionStatuses.NotEnoughData, [], entryCount: 3, minimumEntries: 14, generatedAt: null));

        Assert.Equal(DashboardCard.NoDataYet, RiskPredictionCard(presenter).Value);
    }

    [Fact]
    public void No_forecast_yet_leaves_the_risk_prediction_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowRiskPrediction(null);

        var card = RiskPredictionCard(presenter);

        Assert.Equal(CardState.Empty, card.State);
        Assert.Equal(DashboardCard.NoDataYet, card.Value);
    }

    [Fact]
    public void A_failed_load_leaves_the_risk_prediction_empty_rather_than_stale()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowRiskPrediction(new RiskPredictions(
            RiskPredictionStatuses.Ok,
            [new RiskPredictionItem("weekday_spike", "В петък е по-тежко.", "Планирай предварително.")],
            entryCount: 21,
            minimumEntries: 14,
            generatedAt: DateTimeOffset.UtcNow));

        Assert.Equal(CardState.Loaded, RiskPredictionCard(presenter).State);

        presenter.Failed();

        Assert.Equal(DashboardCard.NoDataYet, RiskPredictionCard(presenter).Value);
    }

    [Theory]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_without_a_risk_prediction_card_ignores_being_shown_one(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Null(presenter.RiskPrediction);

        presenter.ShowRiskPrediction(new RiskPredictions(
            RiskPredictionStatuses.Ok,
            [new RiskPredictionItem("weekday_spike", "В петък е по-тежко.", "Планирай предварително.")],
            entryCount: 21,
            minimumEntries: 14,
            generatedAt: DateTimeOffset.UtcNow));

        Assert.DoesNotContain(presenter.Cards, card => card.Title == "Прогноза за риск");
    }

    [Fact]
    public void The_problem_dashboard_has_exactly_one_risk_prediction_card()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        Assert.NotNull(presenter.RiskPrediction);
        Assert.Same(presenter.RiskPrediction, RiskPredictionCard(presenter));
    }

    [Fact]
    public void The_latest_badge_card_shows_the_newest_badges_name()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowLatestBadge(
        [
            new BadgeAward("seven_day_streak", "Week of Reflection", null, null, DateTimeOffset.UtcNow),
            new BadgeAward("first_journal_entry", "First Steps", null, null, DateTimeOffset.UtcNow.AddDays(-1)),
        ]);

        var card = BadgeCard(presenter);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal("Week of Reflection", card.Value);
    }

    [Fact]
    public void No_badges_yet_leaves_the_badge_card_empty()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowLatestBadge([]);

        Assert.Equal(CardState.Empty, BadgeCard(presenter).State);
        Assert.Equal(DashboardCard.NoDataYet, BadgeCard(presenter).Value);
    }

    [Fact]
    public void A_failed_load_leaves_the_badge_card_empty_rather_than_stale()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowLatestBadge([new BadgeAward("trusted_circle", "Trusted Circle", null, null, DateTimeOffset.UtcNow)]);
        Assert.Equal(CardState.Loaded, BadgeCard(presenter).State);

        presenter.Failed();

        Assert.Equal(DashboardCard.NoDataYet, BadgeCard(presenter).Value);
    }

    [Theory]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_without_a_badge_card_ignores_being_shown_one(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Null(presenter.LatestBadge);

        presenter.ShowLatestBadge([new BadgeAward("trusted_circle", "Trusted Circle", null, null, DateTimeOffset.UtcNow)]);

        Assert.DoesNotContain(presenter.Cards, card => card.Title == "Последна значка");
    }

    [Fact]
    public void The_problem_dashboard_has_exactly_one_badge_card()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        Assert.NotNull(presenter.LatestBadge);
        Assert.Same(presenter.LatestBadge, BadgeCard(presenter));
    }

    [Fact]
    public void The_badge_card_offers_an_action_only_while_the_gamification_screen_is_shown()
    {
        var card = BadgeCard(new DashboardPresenter(AppMode.Problem));

        Assert.Equal(AppFeatures.GamificationEnabled, card.HasAction);
    }

    [Fact]
    public void Every_other_card_keeps_its_action()
    {
        Assert.All(
            AppModes.All
                .SelectMany(mode => new DashboardPresenter(mode).Cards)
                .Where(card => card.Title != "Последна значка"),
            card => Assert.True(card.HasAction, card.Title));
    }

    private static DashboardCard ProfileCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Режим");

    private static DashboardCard NextStepCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Следваща стъпка");

    private static DashboardCard StreakCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Серия дни");

    private static DashboardCard RiskPredictionCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Прогноза за риск");

    private static DashboardCard BadgeCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Последна значка");

    private static ActionPlan PlanOf(params (string Title, bool Done)[] tasks) =>
        new(
            "plan-1",
            "Първата крачка",
            "active",
            "assessment-1",
            DateTimeOffset.UtcNow,
            [
                .. tasks.Select((task, index) => new ActionPlanTask(
                    $"task-{index}", task.Title, null, task.Done, null)),
            ]);
}
