namespace WardlineAI.Maui.Tests;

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

    [Fact]
    public void The_bundled_fallback_is_bulgarian_and_leads_with_112()
    {
        var first = CrisisResourcesService.BundledFallback[0];

        Assert.Equal("112", first.PhoneNumber);
        Assert.All(CrisisResourcesService.BundledFallback, resource => Assert.Equal("BG", resource.Region));
    }

    [Fact]
    public void The_emergency_number_is_first_wherever_the_list_puts_it()
    {
        var other = new CrisisResource("a", "Друг ресурс", null, "0000", null, "BG");
        var foreign = new CrisisResource("b", "Foreign", null, "1111", null, "US");
        var emergency = new CrisisResource("c", "112", null, "112", null, "BG");

        var ordered = CrisisResourcesService.Ordered([foreign, other, emergency]);

        Assert.Equal([emergency, other, foreign], ordered);
    }

    [Fact]
    public void Ordering_keeps_the_given_order_within_a_group()
    {
        var first = new CrisisResource("a", "A", null, "1", null, "BG");
        var second = new CrisisResource("b", "B", null, "2", null, "BG");

        Assert.Equal([first, second], CrisisResourcesService.Ordered([first, second]));
    }

    private static async Task<(ClientHarness Harness, ClientHarness.Services Services)> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return (harness, services);
    }
}
