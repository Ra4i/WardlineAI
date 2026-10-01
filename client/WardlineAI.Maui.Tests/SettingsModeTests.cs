
namespace WardlineAI.Maui.Tests;

public class SettingsModeTests
{
    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void The_preselected_row_maps_back_to_the_mode_it_shows(AppMode mode)
    {
        var index = AppModes.IndexOf(mode);

        Assert.InRange(index, 0, AppModes.All.Count - 1);
        Assert.Equal(mode, AppModes.All[index]);
        Assert.Equal(ModeLabels.For(mode), AppModes.All.Select(ModeLabels.For).ToList()[index]);
    }

    [Fact]
    public void No_mode_yet_means_nothing_is_preselected()
    {
        Assert.Equal(-1, AppModes.IndexOf(null));
    }

    [Fact]
    public void The_picker_offers_exactly_the_three_spec_modes_in_order()
    {
        Assert.Equal(
            ["Имам проблем", "Аз съм родител", "Приятел"],
            AppModes.All.Select(ModeLabels.For));
    }

    [Theory]
    [InlineData(AppMode.Problem, "//problem-dashboard")]
    [InlineData(AppMode.Parent, "//parent-dashboard")]
    [InlineData(AppMode.Friend, "//friend-dashboard")]
    public async Task Changing_mode_from_settings_routes_to_that_modes_dashboard(
        AppMode mode, string expectedRoute)
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Problem);

        Assert.Equal(expectedRoute, await services.Profile.SetModeAsync(mode));
    }

    [Fact]
    public async Task Changing_mode_leaves_the_users_data_untouched()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Problem);

        var before = await services.Profile.GetModeAsync();
        Assert.Equal(AppMode.Problem, before);

        await services.Preferences.UpdateAsync(
            new PreferencesUpdate { AppLockEnabled = true, Language = Languages.English });

        await services.Profile.SetModeAsync(AppMode.Parent);

        var preferences = await services.Preferences.GetAsync();

        Assert.True(preferences.AppLockEnabled);
        Assert.Equal("en", preferences.Language);
        Assert.Equal(AppMode.Parent, await services.Profile.GetModeAsync());
    }

    [Fact]
    public async Task Changing_mode_keeps_the_same_account_and_session()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var sessionsBefore = harness.Api.SessionsCreated;

        await services.Profile.SetModeAsync(AppMode.Friend);
        await services.Profile.SetModeAsync(AppMode.Parent);
        await services.Profile.SetModeAsync(AppMode.Problem);

        Assert.Equal(sessionsBefore, harness.Api.SessionsCreated);

        Assert.Equal(
            AppRoutes.AbsoluteFor(AppMode.Problem),
            await harness.Launch().Router.ResolveStartRouteAsync());
    }

    [Fact]
    public async Task A_refused_change_leaves_the_mode_as_it_was()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Parent);

        harness.Api.FailNextModeUpdate = true;

        await Assert.ThrowsAnyAsync<Exception>(() => services.Profile.SetModeAsync(AppMode.Friend));

        var stored = await services.Profile.GetModeAsync();

        Assert.Equal(AppMode.Parent, stored);
        Assert.Equal(AppModes.IndexOf(AppMode.Parent), AppModes.IndexOf(stored));
    }
}
