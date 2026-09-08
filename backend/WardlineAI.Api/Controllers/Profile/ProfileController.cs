using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Profile;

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

    // What "deleted" means here, stated once: retained, not purged. The row
    // stays — every child table is FK-restricted against hard deletes, see
    // WardlineDbContext's recurring "soft-deleted, never hard-deleted"
    // comment — but nothing about the account is reachable again. This sets
    // the one column that makes that true; AddWardlineAuthentication's
    // OnTokenValidated is what actually enforces it, on every request,
    // including whatever token this very request used to get here.
    //
    // Idempotent: a second call — a retry after a dropped connection, or a
    // race between two requests racing to delete the same still-valid
    // token — finds DeletedAt already set and simply confirms rather than
    // erroring. An invalid or expired token never reaches this action at
    // all; the [Authorize] above already answered that with 401.
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        var user = await LoadAsync(cancellationToken);

        if (user.DeletedAt is null)
        {
            var now = DateTimeOffset.UtcNow;

            user.DeletedAt = now;
            user.IsActive = false;
            user.UpdatedAt = now;

            await database.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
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
