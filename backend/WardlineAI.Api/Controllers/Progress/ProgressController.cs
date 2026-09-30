using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Progress;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Progress;

[ApiController]
[Route("progress")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class ProgressController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProgressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get([FromQuery] string? range, CancellationToken cancellationToken)
    {
        var chosen = string.IsNullOrWhiteSpace(range) ? ProgressRanges.Default : range;

        if (!ProgressRanges.IsKnown(chosen))
        {
            throw new ValidationException(
                $"range must be one of {string.Join(", ", ProgressRanges.All)}.");
        }

        var userId = currentUser.RequireUserId();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-(ProgressRanges.Days(chosen) - 1));

        var snapshots = await database.ProgressSnapshots
            .AsNoTracking()
            .Where(row => row.UserId == userId && row.SnapshotDate >= from && row.SnapshotDate <= today)
            .OrderBy(row => row.SnapshotDate)
            .ToListAsync(cancellationToken);

        return Ok(new ProgressResponse(chosen, [.. snapshots.Select(Describe)]));
    }

    private static ProgressSnapshotResponse Describe(Entities.Progress.ProgressSnapshot snapshot) =>
        new(
            snapshot.SnapshotDate,
            snapshot.Mood,
            snapshot.Craving,
            snapshot.UsedToday,
            snapshot.TasksCompleted,
            snapshot.TasksTotal,
            snapshot.SleepHours,
            snapshot.ActivityMinutes);
}
