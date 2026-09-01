using System.Net;

namespace WardlineAI.Api.Tests;

public class OpenApiTests
{
    [Fact]
    public async Task OpenApi_document_is_served_in_development()
    {
        using var factory = new WardlineApiFactory("Development");

        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_is_absent_outside_development()
    {
        using var factory = new WardlineApiFactory("Production");

        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
