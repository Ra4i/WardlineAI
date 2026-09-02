using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Authentication;

public static class ClaimsPrincipalExtensions
{
    // The `sub` claim holds the anonymous user's GUID and nothing else.
    // MapInboundClaims is switched off in AddWardlineAuthentication, so the
    // claim keeps its JWT name rather than being rewritten to the long
    // ClaimTypes.NameIdentifier URI.
    public static Guid? FindUserId(this ClaimsPrincipal principal)
    {
        var subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(subject, out var userId) ? userId : null;
    }

    // For code that runs behind the session policy, where a missing or
    // unparseable subject means the pipeline is misconfigured rather than that
    // the caller did anything wrong.
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        principal.FindUserId() ?? throw new UnauthorizedException();
}
