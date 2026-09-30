using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class RateLimitingTests(PostgresFixture fixture)
{
    [Fact]
    public async Task A_handful_of_ordinary_requests_never_trips_the_default_limit()
    {
        using var factory = CreateFactory(permitLimit: 5);
        var client = await SignedInClientAsync(factory);

        for (var i = 0; i < 5; i++)
        {
            var response = await client.GetAsync("/test-protected/whoami");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task A_burst_past_the_default_limit_is_throttled_with_a_clear_body()
    {
        using var factory = CreateFactory(permitLimit: 3);
        var client = await SignedInClientAsync(factory);

        for (var i = 0; i < 3; i++)
        {
            var response = await client.GetAsync("/test-protected/whoami");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var throttled = await client.GetAsync("/test-protected/whoami");

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);

        var payload = await throttled.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");

        Assert.Equal("rate_limited", error.GetProperty("code").GetString());
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
    }

    [Fact]
    public async Task Different_tokens_have_independent_limits()
    {
        using var factory = CreateFactory(permitLimit: 2);
        var first = await SignedInClientAsync(factory);
        var second = await SignedInClientAsync(factory);

        await first.GetAsync("/test-protected/whoami");
        await first.GetAsync("/test-protected/whoami");
        var firstThrottled = await first.GetAsync("/test-protected/whoami");

        var secondResponse = await second.GetAsync("/test-protected/whoami");

        Assert.Equal(HttpStatusCode.TooManyRequests, firstThrottled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
    }

    [Fact]
    public async Task An_anonymous_caller_with_no_token_is_partitioned_by_ip_rather_than_crashing()
    {
        using var factory = CreateFactory(permitLimit: 2);

        var response = await factory.CreateClient().PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task A_few_sos_triggers_in_quick_succession_are_never_blocked()
    {
        using var factory = CreateFactory(sosPermitLimit: 5);
        var client = await SignedInClientAsync(factory);

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsync("/sos-events", null);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
    }

    [Fact]
    public async Task A_scripted_flood_of_sos_triggers_is_throttled_with_a_calm_message()
    {
        using var factory = CreateFactory(sosPermitLimit: 3);
        var client = await SignedInClientAsync(factory);

        for (var i = 0; i < 3; i++)
        {
            var response = await client.PostAsync("/sos-events", null);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var throttled = await client.PostAsync("/sos-events", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);

        var payload = await throttled.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");
        var message = error.GetProperty("message").GetString()!;

        Assert.Equal("rate_limited", error.GetProperty("code").GetString());

        Assert.Contains("помощ", message, StringComparison.OrdinalIgnoreCase);
    }

    private WardlineApiFactory CreateFactory(int? permitLimit = null, int? sosPermitLimit = null)
    {
        var overrides = new Dictionary<string, string?>();

        if (permitLimit is { } general)
        {
            overrides["RateLimiting:DefaultPermitLimit"] = general.ToString();
            overrides["RateLimiting:DefaultWindowSeconds"] = "60";
        }

        if (sosPermitLimit is { } sos)
        {
            overrides["RateLimiting:SosPermitLimit"] = sos.ToString();
            overrides["RateLimiting:SosWindowSeconds"] = "60";
        }

        overrides["RateLimiting:QueueLimit"] = "0";

        return new WardlineApiFactory(connectionString: fixture.ConnectionString, configurationOverrides: overrides);
    }

    private static async Task<HttpClient> SignedInClientAsync(WardlineApiFactory factory)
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
