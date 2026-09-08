using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// The chunked-encoding path RequestBodySizeLimitMiddleware cannot see — a
// request with no declared Content-Length passes that middleware
// unmeasured, and only Kestrel's own MaxRequestBodySize (configured once in
// Program.cs) bounds it, enforced mid-stream as the body is actually read.
//
// This does NOT prove a real chunked request over the limit is rejected —
// that would need a real Kestrel listener on a real socket, which
// WebApplicationFactory's in-memory TestServer never starts, and standing
// one up reliably (port allocation, platform-dependent connection-reset
// behaviour on the client side, firewall prompts on a Windows dev machine)
// was judged not worth the fragility it would add to an otherwise
// deterministic suite. What this proves instead is narrower but real: that
// the configuration line in Program.cs actually runs and actually sets the
// same ceiling RequestBodySizeLimitMiddleware enforces on the
// Content-Length path, so the two cannot silently drift apart — which is
// exactly the class of bug this file exists to catch (Program.cs went
// unnoticed missing this entirely until it was pointed out).
public class KestrelRequestBodySizeLimitTests
{
    [Fact]
    public void Kestrel_is_configured_with_the_same_limit_the_middleware_enforces()
    {
        using var factory = new WardlineApiFactory();

        // IConfigureOptions<KestrelServerOptions> callbacks — including
        // ConfigureKestrel in Program.cs — run when KestrelServerOptions is
        // first resolved, regardless of which IServer implementation is
        // actually serving requests. This is what lets the check below run
        // without a real listener.
        var kestrel = factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        Assert.Equal(RequestLimits.MaxBodyBytes, kestrel.Limits.MaxRequestBodySize);
    }
}
