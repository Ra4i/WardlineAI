using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services;

namespace WardlineAI.Api.Tests;

public class AiServiceClientTests
{
    [Fact]
    public void Typed_client_resolves_from_the_container()
    {
        using var factory = new WardlineApiFactory();

        Assert.NotNull(factory.Services.GetRequiredService<AiServiceClient>());
    }

    [Fact]
    public void Typed_client_uses_the_configured_base_url_and_timeout()
    {
        using var factory = new WardlineApiFactory();

        var httpClient = factory.Services
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(nameof(AiServiceClient));

        Assert.Equal(new Uri("http://ai-service.invalid"), httpClient.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(15), httpClient.Timeout);
    }
}
