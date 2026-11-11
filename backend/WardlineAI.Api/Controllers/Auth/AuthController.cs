using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Account;
using WardlineAI.Api.Services.Accounts;

namespace WardlineAI.Api.Controllers.Auth;

[ApiController]
[Route("auth")]
public class AuthController(AccountService accounts, SessionTokenService tokens) : ControllerBase
{
    // Takes a username and password and gives back a token for that account's
    // GUID -- the same claims POST /session issues, so everything downstream
    // treats the two alike and no endpoint has to know which one it got.
    //
    // Anonymous because a caller logging in has no token yet; the per-IP limit
    // is what stands in for one, together with the per-username limit and
    // lockout inside AccountService.
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("credentials")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        [FromBody] CredentialsRequest? request,
        CancellationToken cancellationToken)
    {
        // Nullable on purpose. A non-nullable [FromBody] parameter makes the
        // body required, and MVC would answer a missing one with a 400 before
        // this method ran; optional, every answer that is not a success is the
        // same 401, so there is nothing to learn from which one came back.
        var user = await accounts.AuthenticateAsync(
            request?.Username, request?.Password, cancellationToken);

        // The one place a role claim is ever issued, and only for an account the
        // database already calls an admin. POST /session goes through the
        // overload that has no role at all.
        var (token, expiresAt) = tokens.Issue(user.Id, user.Role);

        return Ok(new SessionResponse(token, user.Id.ToString(), expiresAt));
    }
}
