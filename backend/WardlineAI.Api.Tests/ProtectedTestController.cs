using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;

namespace WardlineAI.Api.Tests;

// Stands in for the feature controllers that do not exist yet, so the session
// policy and the current-user accessor are exercised without the API shipping
// endpoints it has no use for.
[ApiController]
[Route("test-protected")]
public class ProtectedTestController(ICurrentUser currentUser) : ControllerBase
{
    // A bare [Authorize] uses the default policy, which AddWardlineAuthentication
    // sets to the anonymous-session policy.
    [HttpGet("whoami")]
    [Authorize]
    public IActionResult WhoAmI() => Ok(new { userId = currentUser.RequireUserId().ToString() });

    // The same thing named explicitly, to prove the policy is registered.
    [HttpGet("whoami-by-policy")]
    [Authorize(AuthorizationPolicies.AnonymousSession)]
    public IActionResult WhoAmIByPolicy() => Ok(new { userId = User.GetUserId().ToString() });

    [HttpGet("open")]
    [AllowAnonymous]
    public IActionResult Open() => Ok(new { authenticated = currentUser.IsAuthenticated });
}
