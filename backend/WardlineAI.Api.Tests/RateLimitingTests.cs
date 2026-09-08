using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// TASK-032's own verification lines: an ordinary pattern of use stays under
// the configured limit, and a burst past it is throttled with a clear,
// non-alarming body — never a bare 429. Each test overrides RateLimiting's
// configuration to a small permit limit it can actually exhaust in a
// handful of requests, rather than needing hundreds of requests against the
// real, generous production defaults — see WardlineApiFactory's
// configurationOverrides.
[Collection(nameof(PostgresCollection))]
public class RateLimitingTests(PostgresFixture fixture)
{
    // ---- The general, per-token default ----------------------------------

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

    // Two different tokens are two different partitions — see
    // AddWardlineRateLimiting's PartitionKey — so one account being
    // throttled must never affect another's own allowance.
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

        // POST /session itself needs no token — it is how one is first
        // obtained — and falls back to the IP partition.
        var response = await factory.CreateClient().PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- SOS: its own, more generous-in-absolute-terms policy ------------

    [Fact]
    public async Task A_few_sos_triggers_in_quick_succession_are_never_blocked()
    {
        using var factory = CreateFactory(sosPermitLimit: 5);
        var client = await SignedInClientAsync(factory);

        // A person in genuine crisis pressing the button more than once —
        // unsure it registered — must never be the one this throttles.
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

        // Calm and specific to this surface, not a bare rejection — TASK-032's
        // own rule for /sos-events. Asserted by the words that actually make
        // it non-alarming: it points at where help still is, rather than
        // reading like a failure.
        Assert.Contains("помощ", message, StringComparison.OrdinalIgnoreCase);
    }

    // ---- Helpers ------------------------------------------------------------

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

        // Queueing would let a burst past the permit limit wait rather than
        // being rejected outright, which would make these tests flaky about
        // exactly when the throttled response arrives — zero queue keeps
        // rejection immediate and deterministic.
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
