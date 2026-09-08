using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Gamification;

namespace WardlineAI.Api.Controllers.Gamification;

// Reads what GamificationService and ChallengeAssignmentService have
// awarded or assigned. Nothing here awards or assigns anything itself — see
// those services, and the controllers that call them after the events
// TASK-026 and TASK-027 name.
[ApiController]
[Route("gamification")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class GamificationController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    ChallengeAssignmentService challengeAssignment,
    TimeProvider clock) : ControllerBase
{
    [HttpGet("points")]
    [ProducesResponseType<UserPointsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPoints(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var points = await database.UserPoints
            .FirstOrDefaultAsync(record => record.UserId == userId, cancellationToken);

        var totalPoints = points?.TotalPoints ?? 0;
        var level = GamificationLevels.Calculate(totalPoints);

        // No row yet is not scored yet, and reads as the documented starting
        // values rather than a 404 — the same "a fresh account already has an
        // answer" rule UserPreferences.Default follows.
        return Ok(new UserPointsResponse(totalPoints, level.Level, level.Title, level.PointsToNextLevel));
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

    // Today's challenges, assigning them on the spot if nothing has been
    // assigned yet — see ChallengeAssignmentService.EnsureAssignedAsync for
    // why that makes this endpoint immune to the nightly job ever having
    // been late, disabled, or having failed for this particular user.
    [HttpGet("challenges")]
    [ProducesResponseType<IReadOnlyList<ChallengeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetChallenges(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var assignments = await challengeAssignment.EnsureAssignedAsync(userId, today, cancellationToken);

        var response = assignments
            .OrderBy(assignment => assignment.ChallengeTemplate.Code, StringComparer.Ordinal)
            .Select(assignment => new ChallengeResponse(
                assignment.Id.ToString(),
                assignment.ChallengeTemplate.Code,
                assignment.ChallengeTemplate.Title,
                assignment.ChallengeTemplate.Description,
                assignment.IsCompleted,
                assignment.Progress,
                assignment.ChallengeTemplate.RequiredCount))
            .ToList();

        return Ok(response);
    }
}
