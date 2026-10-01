using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class KestrelRequestBodySizeLimitTests
{
    [Fact]
    public void Kestrel_is_configured_with_the_same_limit_the_middleware_enforces()
    {
        using var factory = new WardlineApiFactory();

        var kestrel = factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        Assert.Equal(RequestLimits.MaxBodyBytes, kestrel.Limits.MaxRequestBodySize);
    }
}
