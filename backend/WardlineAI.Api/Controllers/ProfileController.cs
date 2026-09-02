using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers;

[ApiController]
[Route("profile")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class ProfileController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok(Describe(await LoadAsync(cancellationToken)));

    [HttpPatch("mode")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateMode(
        [FromBody] UpdateModeRequest request,
        CancellationToken cancellationToken)
    {
        if (!UserModes.TryParse(request.Mode, out var mode))
        {
            throw new ValidationException(
                $"Mode must be one of: {string.Join(", ", UserModes.All)}.");
        }

        var user = await LoadAsync(cancellationToken);
        user.Mode = mode;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(user));
    }

    private async Task<User> LoadAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // A token can outlive the row it names — a purged account, or a
        // database restored from before the session was issued.
        return await database.Users.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();
    }

    private static ProfileResponse Describe(User user) =>
        new(user.Id.ToString(), user.Mode is { } mode ? UserModes.ToWire(mode) : null);
}
