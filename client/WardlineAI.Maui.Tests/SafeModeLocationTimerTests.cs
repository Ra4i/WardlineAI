namespace WardlineAI.Maui.Tests;

// The client's half of TASK-023's retention rule: while stopped, the timer
// makes no calls at all, and once Stop completes, none arrive later either —
// not paused, not queued, nothing left to send.
public class SafeModeLocationTimerTests
{
    private static readonly TimeSpan ShortInterval = TimeSpan.FromMilliseconds(30);

    [Fact]
    public async Task No_location_is_sent_while_the_timer_has_never_been_started()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider();
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);

        await Task.Delay(TimeSpan.FromMilliseconds(100));

        Assert.False(timer.IsRunning);
        Assert.Equal(0, geolocation.LocationRequests);
        Assert.Empty(harness.Api.ObservedLocationUpdates);
    }

    [Fact]
    public async Task Starting_the_timer_sends_a_location_on_a_fixed_interval()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider();
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);

        timer.Start(ShortInterval);
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(150));

            Assert.True(geolocation.LocationRequests >= 2, "expected more than one tick to have fired");
        }
        finally
        {
            await timer.StopAsync();
        }
    }

    [Fact]
    public async Task Stopping_the_timer_means_nothing_more_is_ever_sent()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider();
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);

        timer.Start(ShortInterval);
        await Task.Delay(TimeSpan.FromMilliseconds(80));

        await timer.StopAsync();
        Assert.False(timer.IsRunning);

        var afterStop = geolocation.LocationRequests;
        var attemptsAfterStop = harness.Api.ObservedLocationUpdates.Count;

        await Task.Delay(TimeSpan.FromMilliseconds(150));

        Assert.Equal(afterStop, geolocation.LocationRequests);
        Assert.Equal(attemptsAfterStop, harness.Api.ObservedLocationUpdates.Count);
    }

    [Fact]
    public async Task A_tick_that_cannot_get_a_position_sends_nothing_but_keeps_running()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider { NextPosition = null };
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);

        timer.Start(ShortInterval);
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));

            Assert.True(geolocation.LocationRequests >= 2);
            Assert.Empty(harness.Api.ObservedLocationUpdates);
        }
        finally
        {
            await timer.StopAsync();
        }
    }

    [Fact]
    public async Task Starting_an_already_running_timer_does_nothing()
    {
        var geolocation = new FakeGeolocationProvider();
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);

        timer.Start(TimeSpan.FromMinutes(5));
        var runningAfterFirstStart = timer.IsRunning;
        timer.Start(TimeSpan.FromMinutes(5));

        Assert.True(runningAfterFirstStart);
        Assert.True(timer.IsRunning);

        await timer.StopAsync();
    }
}
