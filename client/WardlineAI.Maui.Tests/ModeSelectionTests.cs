using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

public class ModeSelectionTests
{
    [Fact]
    public async Task A_first_launch_goes_to_mode_selection()
    {
        var harness = ClientHarness.Create();

        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal($"//{ModeRoutes.ModeSelection}", route);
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
        var routes = AppModes.All.Select(ModeRoutes.For).ToList();

        Assert.Equal(routes.Count, routes.Distinct().Count());
        Assert.DoesNotContain(ModeRoutes.ModeSelection, routes);
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public async Task A_chosen_mode_survives_a_restart_and_skips_selection(AppMode mode)
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(mode);

        // New services, same keystore and same server: a relaunch.
        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal(ModeRoutes.AbsoluteFor(mode), route);
        Assert.Equal(1, harness.Api.SessionsCreated);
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

        Assert.DoesNotContain($"//{ModeRoutes.ModeSelection}", new[] { second, third });
    }

    [Fact]
    public async Task Mode_can_be_changed_later_through_the_same_call()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Problem);

        // What Settings will call in TASK-007: the same method, no second path.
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

        // Nothing was stored, so there is nowhere to navigate to: the user has
        // to stay on the selection screen with all three options still live.
        await Assert.ThrowsAnyAsync<Exception>(() => services.Profile.SetModeAsync(AppMode.Parent));
        Assert.Null(await services.Profile.GetModeAsync());
    }

    // The enum is what keeps an invalid mode from ever reaching the wire.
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

        // Every /profile call carried a bearer token, or the fake would have
        // answered 401 and GetModeAsync would have thrown.
        Assert.NotEqual(0, harness.Api.SessionsCreated);
    }
}
