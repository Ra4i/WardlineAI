using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Account;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Accounts;

namespace WardlineAI.Api.Controllers.Account;

// Optional: a user who never calls this stays anonymous for good, and nothing
// else in the API behaves differently for either kind.
[ApiController]
[Route("account")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class AccountController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    AccountService accounts) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var username = await database.Users
            .Where(user => user.Id == userId)
            .Select(user => user.Username)
            .SingleOrDefaultAsync(cancellationToken);

        return Ok(new AccountResponse(userId.ToString(), username));
    }

    // Attaches a username and password to the caller's existing anonymous user.
    // Requires the anonymous token precisely so that the data already under that
    // GUID stays under it -- this is not registration, it is keeping what is
    // already there.
    //
    // There is no way back and no password reset: with no email address there is
    // nothing to prove an account belongs to anyone. A forgotten password means
    // that account is gone, and the app says so before asking for one.
    [HttpPost("claim")]
    [EnableRateLimiting("credentials")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Claim(
        [FromBody] CredentialsRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ValidationException("Потребителско име и парола са задължителни.");
        }

        return Ok(await accounts.ClaimAsync(
            currentUser.RequireUserId(), request.Username, request.Password, cancellationToken));
    }
}
