namespace WardlineAI.Maui.Tests;

// TASK-024's other rule: logging the trigger is fully decoupled, so
// SosEventsService must never throw — a failure comes back as null, not an
// exception a caller would have to guard against.
public class SosEventsServiceTests
{
    [Fact]
    public async Task A_successful_trigger_returns_the_stored_event()
    {
        var (_, services) = await SignedInAsync();

        var result = await services.SosEvents.TriggerAsync();

        Assert.NotNull(result);
        Assert.False(result!.ContactNotified);
    }

    [Fact]
    public async Task A_failed_trigger_returns_null_rather_than_throwing()
    {
        var (harness, services) = await SignedInAsync();
        harness.Api.FailNextSosTrigger = true;

        var result = await services.SosEvents.TriggerAsync();

        Assert.Null(result);
    }

    [Fact]
    public async Task Every_call_reaches_the_server_even_after_a_failure()
    {
        var (harness, services) = await SignedInAsync();
        harness.Api.FailNextSosTrigger = true;

        await services.SosEvents.TriggerAsync();
        await services.SosEvents.TriggerAsync();

        Assert.Equal(2, harness.Api.SosTriggers);
    }

    private static async Task<(ClientHarness Harness, ClientHarness.Services Services)> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return (harness, services);
    }
}
