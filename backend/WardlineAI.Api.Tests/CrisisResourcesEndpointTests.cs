using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class CrisisResourcesEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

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

    [Fact]
    public async Task A_bulgarian_112_entry_is_present_for_every_caller()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var resources = await client.GetFromJsonAsync<List<CrisisResourceResponse>>("/crisis-resources");

        Assert.NotNull(resources);
        var emergency = Assert.Single(resources, resource => resource.PhoneNumber == "112");

        Assert.Equal("BG", emergency.Region);
        Assert.Equal("112 — Единен европейски номер за спешни повиквания", emergency.Name);
        Assert.Equal("Безплатен, денонощен номер за спешна помощ в България и навсякъде в ЕС.", emergency.Description);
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
