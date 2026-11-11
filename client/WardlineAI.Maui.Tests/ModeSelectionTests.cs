
namespace WardlineAI.Maui.Tests;

public class ModeSelectionTests
{
    // Mode selection is now one screen in, behind the first screen's three
    // choices (WelcomeScreenTests); all three of them land here.
    [Fact]
    public async Task A_first_launch_reaches_mode_selection_through_the_first_screen()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        Assert.Equal($"//{AppRoutes.Welcome}", await services.Router.ResolveStartRouteAsync());
        Assert.Equal($"//{AppRoutes.ModeSelection}", await services.Router.ResolveAfterWelcomeAsync());
    }

    [Theory]
    [InlineData(AppMode.Problem, "//problem-dashboard")]
    [InlineData(AppMode.Parent, "//parent-dashboard")]
    [InlineData(AppMode.Friend, "//friend-dashboard")]
    public async Task Choosing_a_mode_navigates_to_that_modes_dashboard(AppMode mode, string expectedRoute)
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();

        Assert.Equal(expectedRoute, await services.Profile.SetModeAsync(mode));
    }

    [Fact]
    public void Every_mode_has_its_own_screen()
    {
        var routes = AppModes.All.Select(AppRoutes.For).ToList();

        Assert.Equal(routes.Count, routes.Distinct().Count());
        Assert.DoesNotContain(AppRoutes.ModeSelection, routes);
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    public async Task A_chosen_mode_survives_a_restart_and_skips_selection(AppMode mode)
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(mode);

        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal(AppRoutes.AbsoluteFor(mode), route);
        Assert.Equal(1, harness.Api.SessionsCreated);
    }

    [Fact]
    public async Task A_stored_mode_that_is_not_offered_returns_to_selection()
    {
        Assert.False(AppModes.IsSelectable(AppMode.Friend));

        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(AppMode.Friend);

        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal($"//{AppRoutes.ModeSelection}", route);
    }

    [Fact]
    public async Task Mode_selection_is_shown_once_not_on_every_launch()
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(AppMode.Parent);

        var second = await harness.Launch().Router.ResolveStartRouteAsync();
        var third = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.DoesNotContain($"//{AppRoutes.ModeSelection}", new[] { second, third });
    }

    [Fact]
    public async Task Mode_can_be_changed_later_through_the_same_call()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Problem);

        var route = await services.Profile.SetModeAsync(AppMode.Friend);

        Assert.Equal("//friend-dashboard", route);
        Assert.Equal(AppMode.Friend, await services.Profile.GetModeAsync());
    }

    [Fact]
    public async Task A_refused_update_surfaces_as_a_failure_rather_than_a_navigation()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();
        harness.Api.FailNextModeUpdate = true;

        await Assert.ThrowsAnyAsync<Exception>(() => services.Profile.SetModeAsync(AppMode.Parent));
        Assert.Null(await services.Profile.GetModeAsync());
    }

    [Fact]
    public void A_value_outside_the_enum_is_refused_before_any_request()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppModes.ToWire((AppMode)99));
    }

    [Fact]
    public async Task Reading_the_mode_goes_through_the_authenticated_pipeline()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();
        await services.Profile.GetModeAsync();

        Assert.NotEqual(0, harness.Api.SessionsCreated);
    }
}
