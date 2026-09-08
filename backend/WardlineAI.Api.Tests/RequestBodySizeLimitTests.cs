using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// TASK-032: the ceiling on any request body this API accepts, checked
// before model binding ever reads it — see RequestBodySizeLimitMiddleware
// for why this is the layer tested here rather than Kestrel's own
// MaxRequestBodySize, which WebApplicationFactory's in-memory TestServer
// does not exercise.
public class RequestBodySizeLimitTests
{
    [Fact]
    public async Task An_ordinary_small_request_is_unaffected()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/test-errors/validate", new { name = "Fine", amount = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_body_over_the_limit_is_refused_before_it_is_parsed()
    {
        using var factory = new WardlineApiFactory();

        // Comfortably over the ceiling — the exact content is irrelevant,
        // this never reaches model binding.
        var oversizedName = new string('a', (int)RequestLimits.MaxBodyBytes + 1);
        var payload = new StringContent(
            JsonSerializer.Serialize(new { name = oversizedName, amount = 1 }),
            Encoding.UTF8,
            "application/json");

        var response = await factory.CreateClient().PostAsync("/test-errors/validate", payload);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = body.GetProperty("error");

        Assert.Equal("payload_too_large", error.GetProperty("code").GetString());
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
    }

    // The check reads Content-Length rather than a route or a controller's
    // own attributes, so it applies uniformly — including to a route that
    // does not exist at all, which must still be refused before Kestrel's
    // own missing-route handling ever runs.
    [Fact]
    public async Task The_limit_applies_even_to_an_unmatched_route()
    {
        using var factory = new WardlineApiFactory();

        var oversized = new string('a', (int)RequestLimits.MaxBodyBytes + 1);
        var payload = new StringContent(oversized, Encoding.UTF8, "text/plain");

        var response = await factory.CreateClient().PostAsync("/no-such-route", payload);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}
