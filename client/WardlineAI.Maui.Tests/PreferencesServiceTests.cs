using System.Text.Json;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

public class PreferencesServiceTests
{
    [Fact]
    public async Task Load_reflects_the_servers_defaults()
    {
        var services = await SignedInAsync();

        var preferences = await services.Preferences.GetAsync();

        Assert.True(preferences.NotificationsEnabled);
        Assert.False(preferences.SafeModeDefault);
        Assert.False(preferences.AppLockEnabled);
        Assert.Equal("bg", preferences.Language);
    }

    [Fact]
    public async Task A_change_is_sent_and_the_complete_set_comes_back()
    {
        var services = await SignedInAsync();

        var updated = await services.Preferences.UpdateAsync(new PreferencesUpdate { AppLockEnabled = true });

        Assert.True(updated.AppLockEnabled);
        Assert.True(updated.NotificationsEnabled);
        Assert.Equal("bg", updated.Language);
    }

    // The point of the nullable update DTO: toggling one switch must not send
    // the other three and clobber a change made elsewhere.
    [Fact]
    public async Task Only_the_changed_key_is_put_on_the_wire()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        await services.Preferences.UpdateAsync(new PreferencesUpdate { SafeModeDefault = true });

        var body = JsonSerializer.Deserialize<JsonElement>(Assert.Single(harness.Api.ObservedPreferenceUpdates));
        Assert.Equal(["safeModeDefault"], body.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task A_language_change_sends_only_the_language()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        await services.Preferences.UpdateAsync(new PreferencesUpdate { Language = Languages.English });

        var body = JsonSerializer.Deserialize<JsonElement>(Assert.Single(harness.Api.ObservedPreferenceUpdates));
        Assert.Equal("en", body.GetProperty("language").GetString());
        Assert.Single(body.EnumerateObject());
    }

    [Fact]
    public async Task Successive_changes_accumulate_rather_than_reset_each_other()
    {
        var services = await SignedInAsync();

        await services.Preferences.UpdateAsync(new PreferencesUpdate { NotificationsEnabled = false });
        await services.Preferences.UpdateAsync(new PreferencesUpdate { AppLockEnabled = true });
        var final = await services.Preferences.UpdateAsync(
            new PreferencesUpdate { Language = Languages.English });

        Assert.False(final.NotificationsEnabled);
        Assert.True(final.AppLockEnabled);
        Assert.Equal("en", final.Language);
    }

    [Fact]
    public async Task A_setting_survives_a_relaunch()
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Preferences.UpdateAsync(new PreferencesUpdate { SafeModeDefault = true });

        // New services over the same keystore and server: a relaunch.
        var second = harness.Launch();
        await second.Router.ResolveStartRouteAsync();

        Assert.True((await second.Preferences.GetAsync()).SafeModeDefault);
        Assert.Equal(1, harness.Api.SessionsCreated);
    }

    [Fact]
    public async Task A_refused_change_throws_and_stores_nothing()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.FailNextPreferencesUpdate = true;

        await Assert.ThrowsAnyAsync<Exception>(
            () => services.Preferences.UpdateAsync(new PreferencesUpdate { AppLockEnabled = true }));

        // The page rebinds from a fresh GET after a failure, and this is what it
        // will see: the change did not happen.
        Assert.False((await services.Preferences.GetAsync()).AppLockEnabled);
    }

    [Fact]
    public async Task Preferences_go_through_the_authenticated_pipeline()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        // No session established first: the auth handler has to create one, or
        // the fake answers 401 and this throws.
        var preferences = await services.Preferences.GetAsync();

        Assert.NotNull(preferences);
        Assert.Equal(1, harness.Api.SessionsCreated);
    }

    [Fact]
    public void Language_lookup_survives_a_value_this_build_does_not_know()
    {
        Assert.Equal(0, Languages.IndexOf(Languages.Bulgarian));
        Assert.Equal(1, Languages.IndexOf(Languages.English));
        Assert.Equal(-1, Languages.IndexOf("de"));
        Assert.Equal(-1, Languages.IndexOf(null));
    }

    [Fact]
    public void Every_supported_language_has_a_display_name_of_its_own()
    {
        var names = Languages.All.Select(Languages.DisplayNameOf).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, name => Assert.NotEmpty(name));
    }

    // Settings and mode live on the same user; changing one must not disturb
    // the other.
    [Fact]
    public async Task Changing_a_preference_leaves_the_chosen_mode_alone()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Router.ResolveStartRouteAsync();
        await services.Profile.SetModeAsync(AppMode.Parent);
        await services.Preferences.UpdateAsync(new PreferencesUpdate { Language = Languages.English });

        Assert.Equal(AppMode.Parent, await services.Profile.GetModeAsync());
    }

    private static async Task<ClientHarness.Services> SignedInAsync()
    {
        var services = ClientHarness.Create().Launch();
        await services.Router.ResolveStartRouteAsync();

        return services;
    }
}
