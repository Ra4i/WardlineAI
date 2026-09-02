using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Controllers;

// Anonymous session issuance. This is the whole of WardlineAI's authentication:
// there is no sign-up, no credentials and no profile.
[ApiController]
[Route("session")]
public class SessionController(WardlineDbContext database, SessionTokenService tokens) : ControllerBase
{
    // Creates a brand new anonymous user. Every identity column stays null, so
    // the row holds nothing but a generated GUID and its timestamps.
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var user = new User();

        database.Users.Add(user);
        await database.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, Issue(user.Id));
    }

    // Reissue-on-use: every successful call returns a token valid for a further
    // full lifetime, so an app opened even once a month never expires. The
    // client calls this at launch with its stored token and replaces it with
    // whatever comes back; a 401 means start over with POST /session.
    // See docs/authentication.md.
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
