using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class CrisisResourcesEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    // TASK-024's own verification line: a brand-new, zero-setup account can
    // see crisis resources — no trusted contact, no Safe Mode, nothing
    // configured beyond having a session at all.
    [Fact]
    public async Task A_fresh_zero_setup_account_can_read_crisis_resources()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.GetAsync("/crisis-resources");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var resources = await response.Content.ReadFromJsonAsync<List<CrisisResourceResponse>>();
        Assert.NotEmpty(resources!);
    }

    // Crisis resources are not mode-scoped — CrisisResourcesController applies
    // no mode filter, only IsActive — so every signed-in caller sees the same
    // list regardless of Problem/Parent/Friend mode. The chat flow's own
    // crisis nodes (ai-service/app/data/psychologist_flow.json,
    // parent_flow.json) tell a user in immediate danger to call 112; this is
    // the test that the structured resource list this screen actually renders
    // carries that same number, not just US/UK/GLOBAL ones a Bulgarian user
    // cannot use.
    [Fact]
    public async Task A_bulgarian_112_entry_is_present_for_every_caller()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var resources = await client.GetFromJsonAsync<List<CrisisResourceResponse>>("/crisis-resources");

        Assert.NotNull(resources);
        var bulgaria = Assert.Single(resources, resource => resource.Region == "BG");

        Assert.Equal("112", bulgaria.PhoneNumber);
    }

    [Fact]
    public async Task Only_active_resources_are_returned()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await using (var context = fixture.CreateContext())
        {
            context.CrisisResources.Add(new CrisisResource
            {
                Name = "Retired Hotline",
                IsActive = false,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });

            await context.SaveChangesAsync();
        }

        var resources = await client.GetFromJsonAsync<List<CrisisResourceResponse>>("/crisis-resources");

        Assert.DoesNotContain(resources!, resource => resource.Name == "Retired Hotline");
    }

    [Fact]
    public async Task Crisis_resources_require_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().GetAsync("/crisis-resources");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<HttpClient> CreateSignedInClientAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
