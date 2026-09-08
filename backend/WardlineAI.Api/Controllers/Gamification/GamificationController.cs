using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Controllers.Gamification;

// Reads what GamificationService has awarded. Nothing here awards anything —
// see the service, and the controllers that call it after the events
// TASK-026 names.
[ApiController]
[Route("gamification")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class GamificationController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("points")]
    [ProducesResponseType<UserPointsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPoints(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var points = await database.UserPoints
            .FirstOrDefaultAsync(record => record.UserId == userId, cancellationToken);

        // No row yet is not scored yet, and reads as the documented starting
        // values rather than a 404 — the same "a fresh account already has an
        // answer" rule UserPreferences.Default follows.
        return Ok(new UserPointsResponse(points?.TotalPoints ?? 0, points?.Level ?? 1));
    }

    [HttpGet("badges")]
    [ProducesResponseType<IReadOnlyList<BadgeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetBadges(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var awarded = await database.UserBadges
            .Where(userBadge => userBadge.UserId == userId)
            .OrderByDescending(userBadge => userBadge.AwardedAt)
            .Select(userBadge => new BadgeResponse(
                userBadge.Badge.Code,
                userBadge.Badge.Name,
                userBadge.Badge.Description,
                userBadge.Badge.IconUrl,
                userBadge.AwardedAt))
            .ToListAsync(cancellationToken);

        return Ok(awarded);
    }
}
