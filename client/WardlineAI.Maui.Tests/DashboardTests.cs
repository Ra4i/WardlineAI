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
    public void A_placeholder_card_names_the_task_that_will_fill_it_in()
    {
        var card = new DashboardCard("Серия дни", "Виж", AppRoutes.ActionPlan).Awaiting("TASK-016");

        Assert.Equal(CardState.Placeholder, card.State);
        Assert.Contains(DashboardCard.NotYetAvailable, card.Value);
        Assert.Contains("TASK-016", card.Value);
        Assert.False(card.CanRetry);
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
    public void Every_stubbed_feature_is_labelled_as_one()
    {
        Assert.All(
            AppModes.All
                .SelectMany(mode => new DashboardPresenter(mode).Cards)
                .Where(card => card.State is CardState.Placeholder),
            card =>
            {
                Assert.StartsWith(DashboardCard.NotYetAvailable, card.Value);
                Assert.Contains("TASK-", card.Value);
            });
    }

    // ---- Each mode's dashboard ----------------------------------------------

    [Theory]
    [InlineData(AppMode.Problem, new[]
    {
        "Режим", "Серия дни", "Следваща стъпка", "Последна значка", "Оценка на риска",
        "Чат", "Дневник", "Обучение", "SOS",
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

        Assert.Equal(ModeLabels.Parent, presenter.Cards[0].Value);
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
    public void A_failure_does_not_turn_a_stub_into_an_error()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Failed();

        // A feature that does not exist yet has not failed, and saying it has
        // would send someone looking for a network problem.
        Assert.Equal(3, presenter.Cards.Count(card => card.State is CardState.Placeholder));
    }

    [Fact]
    public void Retrying_after_a_failure_recovers_the_dashboard()
    {
        var presenter = new DashboardPresenter(AppMode.Friend);

        presenter.Loading();
        presenter.Failed();
        presenter.Loading();
        presenter.Show(AppMode.Friend);

        Assert.Equal(ModeLabels.Friend, presenter.Cards[0].Value);
        Assert.DoesNotContain(presenter.Cards, card => card.State is CardState.Error);
    }
}
