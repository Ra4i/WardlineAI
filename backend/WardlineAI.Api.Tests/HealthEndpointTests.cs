using System.Net;
using System.Net.Http.Json;

namespace WardlineAI.Api.Tests;

public class HealthEndpointTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Health_returns_ok_without_touching_the_database(string environmentName)
    {
        using var factory = new WardlineApiFactory(environmentName);

        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("ok", body?["status"]);
    }
}
