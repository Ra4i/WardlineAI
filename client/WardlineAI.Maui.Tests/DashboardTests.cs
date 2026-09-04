using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The dashboards, as far as they can be checked off a device: what each mode's
// card set is, and what a load, a failure and a retry do to it.
//
// DashboardCardView draws whatever the card says and decides nothing, so there
// is nothing in it left to test here — which is the point of keeping the four
// states in DashboardCard rather than in the view.
public class DashboardTests
{
    // ---- The card component's states ----------------------------------------

    [Fact]
    public void A_card_starts_loading_and_shows_no_value()
    {
        var card = new DashboardCard("Серия дни", "Виж", AppRoutes.ActionPlan);

        Assert.Equal(CardState.Loading, card.State);

        // The whole reason for a Loading state: a card that shows "0" while it
        // waits has reported a measurement it does not have.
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

        // Not a blank card: there is something on screen explaining the state.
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

        // The card is still a way to the screen behind it, not a dead tile.
        Assert.False(card.CanRetry);
        Assert.Equal(AppRoutes.ActionPlan, card.ActionRoute);
    }

    // A link card has nothing to fetch, so it is usable from the moment it
    // exists — including when the backend is unreachable.
    [Fact]
    public void A_link_card_is_ready_without_a_backend_call()
    {
        var card = DashboardCard.Link(ScreenLabels.Sos, "Спешна помощ", AppRoutes.Sos);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Null(card.Value);
        Assert.Equal(AppRoutes.Sos, card.ActionRoute);
    }

    // ---- Never fake numbers -------------------------------------------------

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

    // Internal task ids are for the source, never for a screen. Asserted across
    // every mode and every state a card can be left in, because the tag used to
    // be produced by the card itself and could come back anywhere.
    [Fact]
    public void No_card_on_any_dashboard_ever_shows_an_internal_task_id()
    {
        var presenters = AppModes.All.Select(mode => new DashboardPresenter(mode)).ToList();

        // Freshly built, mid-load, failed, and after a plan that came back empty
        // — every state the user can actually catch a card in.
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

    // ---- Each mode's dashboard ----------------------------------------------

    [Theory]
    [InlineData(AppMode.Problem, new[]
    {
        "Чат", "Серия дни", "Оценка на риска", "Следваща стъпка", "Последна значка",
        "Обучение", "Дневник", "Режим", "SOS",
    })]
    [InlineData(AppMode.Parent, new[]
    {
        "Режим", "Доверен контакт", "Безопасен режим", "Асистент за родители", "Насоки",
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

    // ---- The dashboards must not break the navigation shell -----------------

    // The easiest way to break TASK-008 by accident is a card pointing at a
    // route nobody registered. AppNavigator would refuse it and the button would
    // simply do nothing, which is exactly the kind of bug that survives to QA.
    [Fact]
    public void Every_card_points_at_a_route_the_shell_knows()
    {
        Assert.All(
            AppModes.All.SelectMany(mode => new DashboardPresenter(mode).Cards),
            card => Assert.True(AppRoutes.IsKnown(card.ActionRoute), $"{card.Title} -> {card.ActionRoute}"));
    }

    // A card whose route belongs to another mode's tab bar would navigate the
    // user out of their own mode.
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

        // Excludes the routes this mode also declares — parent and friend share
        // screen kinds, but never the same route.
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

    // ---- What a load and a failure do to a whole dashboard ------------------

    [Fact]
    public void A_dashboard_shows_the_mode_the_api_returned_not_the_one_it_assumed()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Loading();
        presenter.Show(AppMode.Parent);

        // Found by title rather than by index: the profile card sits eighth on
        // this dashboard and first on the other two, and which mode it reports
        // is what this test is about.
        Assert.Equal(ModeLabels.Parent, ProfileCard(presenter).Value);
    }

    // The requirement is a retry-able error state, not a blank screen. On a
    // safety app that is more than a nicety: one of the cards still standing on
    // the problem dashboard is the route to SOS.
    [Fact]
    public void A_failed_load_leaves_every_quick_link_working()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Loading();
        presenter.Failed();

        var failed = presenter.Cards.Where(card => card.State is CardState.Error).ToList();

        Assert.Single(failed);
        Assert.True(failed[0].CanRetry);

        // Everything else is untouched — still readable, still navigable.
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

        // A feature that does not exist yet has not failed, and saying it has
        // would send someone looking for a network problem. Three on this
        // dashboard: the streak, the next step and the badge.
        Assert.Equal(3, presenter.Cards.Count(card => card.State is CardState.Empty));

        // Exactly one card carries the failure, and it is the one with a retry.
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

    // ---- The next step, from the plan endpoint ------------------------------

    // GET /action-plans/current exists, so this card shows real data rather
    // than an empty state — the first task the user has not ticked off.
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

    // Someone who has not finished a questionnaire has no plan. That is an
    // ordinary state, not a failure, and not a reason to invent a step.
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

    // What the page does when the plan call throws: the same empty state, so a
    // dropped connection cannot leave a stale step on screen. The connection
    // itself is reported by the profile card, which carries the retry.
    [Fact]
    public void A_failed_load_leaves_the_next_step_empty_rather_than_stale()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(PlanOf(("Раздвижи се 20 минути", false)));
        Assert.Equal(CardState.Loaded, NextStepCard(presenter).State);

        presenter.Failed();

        Assert.Equal(DashboardCard.NoDataYet, NextStepCard(presenter).Value);
    }

    // Only the problem dashboard has a plan card, which is how DashboardPage
    // knows not to fetch a plan it has nowhere to put.
    [Theory]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void A_dashboard_without_a_plan_card_asks_for_no_plan(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Null(presenter.NextStep);

        // And telling it about a plan anyway changes nothing.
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

    // ---- Helpers ------------------------------------------------------------

    // The one card with a load state, wherever its mode places it.
    private static DashboardCard ProfileCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Режим");

    private static DashboardCard NextStepCard(DashboardPresenter presenter) =>
        presenter.Cards.Single(card => card.Title == "Следваща стъпка");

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
