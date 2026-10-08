using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Controllers.Session;

[ApiController]
[Route("session")]
public class SessionController(WardlineDbContext database, SessionTokenService tokens) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("session")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var user = new User();

        database.Users.Add(user);
        await database.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, Issue(user.Id));
    }

    [HttpGet]
    [Authorize(AuthorizationPolicies.AnonymousSession)]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Current() => Ok(Issue(User.GetUserId()));

    private SessionResponse Issue(Guid userId)
    {
        var (token, expiresAt) = tokens.Issue(userId);

        return new SessionResponse(token, userId.ToString(), expiresAt);
    }
}
