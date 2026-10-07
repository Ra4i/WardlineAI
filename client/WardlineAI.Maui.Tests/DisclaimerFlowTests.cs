namespace WardlineAI.Maui.Tests;

public class DisclaimerFlowTests
{
    private static ClientHarness UnacceptedHarness() =>
        new(new FakeSessionApi(), new FakeSessionStore(), new FakeDisclaimerConsentStore(accepted: false));

    [Fact]
    public async Task A_first_launch_goes_to_the_disclaimer_before_anything_else()
    {
        var harness = UnacceptedHarness();

        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal($"//{AppRoutes.Disclaimer}", route);
    }

    [Fact]
    public async Task Accepting_the_disclaimer_resolves_straight_to_mode_selection()
    {
        var harness = UnacceptedHarness();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();

        harness.Disclaimer.MarkAccepted();
        var route = await services.Router.ResolveAfterDisclaimerAsync();

        Assert.Equal($"//{AppRoutes.ModeSelection}", route);
    }

    [Fact]
    public async Task The_disclaimer_is_shown_once_not_on_every_launch()
    {
        var harness = UnacceptedHarness();

        await harness.Launch().Router.ResolveStartRouteAsync();
        harness.Disclaimer.MarkAccepted();

        var second = await harness.Launch().Router.ResolveStartRouteAsync();
        var third = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.DoesNotContain($"//{AppRoutes.Disclaimer}", new[] { second, third });
    }

    [Fact]
    public async Task An_already_accepted_device_skips_straight_to_mode_selection()
    {
        var harness = ClientHarness.Create();

        var route = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal($"//{AppRoutes.ModeSelection}", route);
    }

    [Fact]
    public async Task Declining_is_not_possible_only_accepting_moves_past_it()
    {
        var harness = UnacceptedHarness();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();

        Assert.False(harness.Disclaimer.HasAccepted);
        Assert.Equal($"//{AppRoutes.Disclaimer}", await services.Router.ResolveStartRouteAsync());
    }

    [Fact]
    public void The_disclaimer_route_is_declared_but_not_a_tab_in_any_mode()
    {
        Assert.Contains(AppRoutes.Disclaimer, AppRoutes.Declared);

        Assert.All(
            AppModes.All.SelectMany(AppRoutes.TabsFor),
            screen => Assert.NotEqual(AppRoutes.Disclaimer, Screens.ToSlug(screen)));
    }
}
