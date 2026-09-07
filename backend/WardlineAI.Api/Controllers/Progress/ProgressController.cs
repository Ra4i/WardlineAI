using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Progress;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Progress;

// Serves the rollups ProgressRollupService writes overnight — TASK-017's
// charts, and the dashboard summary TASK-009 stubbed, read this and nothing
// else.
//
// Nothing here aggregates on the fly. A request for ninety days of someone's
// diary and task history, recomputed on every page load, is the kind of query
// that is cheap in a demo and expensive at three years of daily use; the
// nightly job already did the work once, and this endpoint's whole job is to
// hand back what it wrote.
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
