namespace WardlineAI.Maui.Tests;

// TASK-024's own verification line: the local fallback prevents a blank
// screen on network failure, and it renders for a zero-setup account too.
public class CrisisResourcesServiceTests
{
    [Fact]
    public async Task A_live_answer_from_the_server_is_preferred()
    {
        var (harness, services) = await SignedInAsync();

        var resources = await services.CrisisResources.GetAsync();

        Assert.Equal(harness.Api.CrisisResources, resources);
    }

    [Fact]
    public async Task A_network_failure_falls_back_to_the_bundled_copy()
    {
        var (harness, services) = await SignedInAsync();
        harness.Api.FailCrisisResources = true;

        var resources = await services.CrisisResources.GetAsync();

        Assert.Equal(CrisisResourcesService.BundledFallback, resources);
    }

    [Fact]
    public async Task An_empty_server_answer_also_falls_back_to_the_bundled_copy()
    {
        var (harness, services) = await SignedInAsync();
        harness.Api.CrisisResources = [];

        var resources = await services.CrisisResources.GetAsync();

        Assert.Equal(CrisisResourcesService.BundledFallback, resources);
    }

    [Fact]
    public void The_bundled_fallback_is_never_empty()
    {
        Assert.NotEmpty(CrisisResourcesService.BundledFallback);
    }

    private static async Task<(ClientHarness Harness, ClientHarness.Services Services)> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return (harness, services);
    }
}
