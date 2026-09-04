using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers;

// Stores and exposes preference values. Acting on them — actually sending a
// notification, actually defaulting to safe mode — belongs to the features that
// own those behaviours.
[ApiController]
[Route("preferences")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class PreferencesController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    // Always the complete set, never a partial one: a caller reading a
    // preference should not have to know what the defaults are.
    [HttpGet]
    [ProducesResponseType<UserPreferences>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok((await LoadAsync(cancellationToken)).Preferences);

    [HttpPatch]
    [ProducesResponseType<UserPreferences>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(
        [FromBody] UpdatePreferencesRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Language is not null && !Languages.IsSupported(request.Language))
        {
            throw new ValidationException(
                $"Language must be one of: {string.Join(", ", Languages.All)}.");
        }

        var user = await LoadAsync(cancellationToken);
        var current = user.Preferences;

        // Absent means "leave alone", not "reset to default".
        user.Preferences = current with
        {
            NotificationsEnabled = request.NotificationsEnabled ?? current.NotificationsEnabled,
            SafeModeDefault = request.SafeModeDefault ?? current.SafeModeDefault,
            AppLockEnabled = request.AppLockEnabled ?? current.AppLockEnabled,
            Language = request.Language ?? current.Language,
        };

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(cancellationToken);

        return Ok(user.Preferences);
    }

    private async Task<User> LoadAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // A token can outlive the row it names — a purged account, or a
        // database restored from before the session was issued.
        return await database.Users.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();
    }
}
