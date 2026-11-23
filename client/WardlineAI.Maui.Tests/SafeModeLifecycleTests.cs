namespace WardlineAI.Maui.Tests;

public class SafeModeLifecycleTests
{
    [Fact]
    public async Task At_launch_an_active_safe_mode_shows_the_banner_and_restarts_location_reports()
    {
        var (harness, services, geolocation, timer, indicator, lifecycle) = await ArrangeAsync();
        await ActivateOnServerAsync(services);

        await lifecycle.OnLaunchAsync();

        try
        {
            Assert.True(indicator.IsActive);
            Assert.True(timer.IsRunning);

            // The first tick of a freshly started timer reports straight away.
            await WaitForAsync(() => harness.Api.ObservedLocationUpdates.Count >= 1);
            Assert.True(geolocation.LocationRequests >= 1);
        }
        finally
        {
            await timer.StopAsync();
        }
    }

    [Fact]
    public async Task At_launch_an_inactive_safe_mode_shows_no_banner_and_sends_nothing()
    {
        var (harness, _, geolocation, timer, indicator, lifecycle) = await ArrangeAsync();

        await lifecycle.OnLaunchAsync();
        await Task.Delay(100);

        Assert.False(indicator.IsActive);
        Assert.False(timer.IsRunning);
        Assert.Equal(0, geolocation.LocationRequests);
        Assert.Empty(harness.Api.ObservedLocationUpdates);
    }

    [Fact]
    public async Task Returning_to_the_app_reports_a_location_at_once_instead_of_waiting_for_the_next_tick()
    {
        var (harness, services, geolocation, timer, _, lifecycle) = await ArrangeAsync();
        await ActivateOnServerAsync(services);

        await lifecycle.OnLaunchAsync();

        try
        {
            await WaitForAsync(() => harness.Api.ObservedLocationUpdates.Count >= 1);
            var before = harness.Api.ObservedLocationUpdates.Count;
            var requestsBefore = geolocation.LocationRequests;

            await lifecycle.OnResumeAsync();

            // The timer's interval is five minutes, so this is the resume's own report.
            Assert.Equal(before + 1, harness.Api.ObservedLocationUpdates.Count);
            Assert.Equal(requestsBefore + 1, geolocation.LocationRequests);
            Assert.True(timer.IsRunning);
        }
        finally
        {
            await timer.StopAsync();
        }
    }

    [Fact]
    public async Task Resuming_into_a_safe_mode_that_is_off_stops_the_timer_and_clears_the_banner()
    {
        var (harness, services, _, timer, indicator, lifecycle) = await ArrangeAsync();
        await ActivateOnServerAsync(services);

        await lifecycle.OnLaunchAsync();
        await WaitForAsync(() => harness.Api.ObservedLocationUpdates.Count >= 1);
        Assert.True(indicator.IsActive);

        await services.SafeMode.DeactivateAsync();
        var sent = harness.Api.ObservedLocationUpdates.Count;

        await lifecycle.OnResumeAsync();

        Assert.False(indicator.IsActive);
        Assert.False(timer.IsRunning);
        Assert.Equal(sent, harness.Api.ObservedLocationUpdates.Count);
    }

    [Fact]
    public async Task The_server_status_carries_the_effective_minimum_for_the_screen_to_show()
    {
        var (_, services, _, _, _, _) = await ArrangeAsync();

        var status = await services.SafeMode.GetStatusAsync();

        Assert.Equal(15, status.MinInactivityThresholdMinutes);
        Assert.Equal(
            "Минимум: 15 минути",
            string.Format(SafetyLabels.SafeModeThresholdMinimum, status.MinInactivityThresholdMinutes));
    }

    // The promise made to the person must match what the code does: contacts are
    // told, with the last known location, after silence. Nothing is live, and
    // nothing lets a contact open a page.
    [Fact]
    public void The_consent_and_explanation_texts_promise_only_what_the_code_does()
    {
        foreach (var text in new[]
        {
            SafetyLabels.ConsentBody,
            SafetyLabels.ConsentLocationItem,
            SafetyLabels.SafeModeExplanation,
        })
        {
            Assert.DoesNotContain("могат да виждат", text, StringComparison.Ordinal);
            Assert.Contains("последното известно", text, StringComparison.Ordinal);
            Assert.Contains("не покажеш активност", text, StringComparison.Ordinal);
        }

        Assert.Contains("не се следи на живо", SafetyLabels.SafeModeExplanation, StringComparison.Ordinal);
        Assert.Contains("само докато приложението е отворено", SafetyLabels.SafeModeLocationOnlyWhileOpen, StringComparison.Ordinal);
    }

    private static async Task<(
        ClientHarness Harness,
        ClientHarness.Services Services,
        FakeGeolocationProvider Geolocation,
        SafeModeLocationTimer Timer,
        SafeModeIndicator Indicator,
        SafeModeLifecycle Lifecycle)> ArrangeAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider();
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);
        var indicator = new SafeModeIndicator();

        return (harness, services, geolocation, timer, indicator, new SafeModeLifecycle(services.SafeMode, timer, indicator));
    }

    private static async Task ActivateOnServerAsync(ClientHarness.Services services)
    {
        var contact = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

        await services.SafeMode.ActivateAsync([contact.Id], 30);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(20);
        }

        Assert.True(condition(), "the condition was not met in time");
    }
}
