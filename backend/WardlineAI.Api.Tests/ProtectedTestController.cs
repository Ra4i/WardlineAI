using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;

namespace WardlineAI.Api.Tests;

[ApiController]
[Route("test-protected")]
public class ProtectedTestController(ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("whoami")]
    [Authorize]
    public IActionResult WhoAmI() => Ok(new { userId = currentUser.RequireUserId().ToString() });

    [HttpGet("whoami-by-policy")]
    [Authorize(AuthorizationPolicies.AnonymousSession)]
    public IActionResult WhoAmIByPolicy() => Ok(new { userId = User.GetUserId().ToString() });

    [HttpGet("open")]
    [AllowAnonymous]
    public IActionResult Open() => Ok(new { authenticated = currentUser.IsAuthenticated });
}
