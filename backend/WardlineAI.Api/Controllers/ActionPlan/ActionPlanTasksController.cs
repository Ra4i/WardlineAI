using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Gamification;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Gamification;

namespace WardlineAI.Api.Controllers.ActionPlan;

// Ticking a task off, and taking it back.
//
// Both directions matter equally. A plan people cannot undo is a plan they stop
// being honest with: someone who taps the wrong row and cannot fix it either
// leaves a lie on their record or stops ticking anything off, and adaptation
// then reads that record as evidence about what they can manage. Undo is not a
// convenience here, it is what keeps the history worth adapting on.
[ApiController]
[Route("action-plan-tasks")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class ActionPlanTasksController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    GamificationService gamification,
    ChallengeCompletionService challengeCompletion,
    TimeProvider clock,
    ILogger<ActionPlanTasksController> logger) : ControllerBase
{
    // Marks a task done, and records when.
    //
    // Idempotent: completing an already-completed task returns it untouched,
    // original timestamp and all. A double tap, or a retry after a dropped
    // connection, must not rewrite when someone actually did the thing —
    // and must not award a second batch of points for one completion.
    [HttpPatch("{id:guid}/complete")]
    [ProducesResponseType<ActionPlanTaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var task = await LoadAsync(id, cancellationToken);

        if (!task.IsCompleted)
        {
            var now = clock.GetUtcNow();

            task.IsCompleted = true;
            task.CompletedAt = now;
            task.UpdatedAt = now;

            await database.SaveChangesAsync(cancellationToken);

            // TASK-026/TASK-027, best-effort: a points/badges/challenge
            // failure must never turn a completion the user just made into a
            // failed request.
            try
            {
                var userId = currentUser.RequireUserId();

                await gamification.AwardPointsAsync(
                    userId, GamificationPointValues.TaskCompleted, cancellationToken);
                await gamification.EvaluateBadgesAsync(userId, cancellationToken);
                await challengeCompletion.NotifyEventAsync(
                    userId, ChallengeEventType.ActionPlanTaskCompleted, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Gamification update failed after completing task {TaskId}.", id);
            }
        }

        return Ok(Describe(task));
    }

    // Takes it back.
    //
    // The completion timestamp is cleared rather than kept: a task that is not
    // complete has no time at which it was, and leaving the old value behind
    // would put a row in the history that says both things at once.
    [HttpPatch("{id:guid}/uncomplete")]
    [ProducesResponseType<ActionPlanTaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Uncomplete(Guid id, CancellationToken cancellationToken)
    {
        var task = await LoadAsync(id, cancellationToken);

        if (task.IsCompleted)
        {
            task.IsCompleted = false;
            task.CompletedAt = null;
            task.UpdatedAt = clock.GetUtcNow();

            await database.SaveChangesAsync(cancellationToken);
        }

        return Ok(Describe(task));
    }

    // The caller's own task, or a 404.
    //
    // Scoped through the plan to the user, and 404 rather than 403 for anyone
    // else's: whether a task id exists is not something to confirm to someone
    // who cannot read it. Tasks on a superseded plan are still the user's own
    // and can still be ticked off — someone finishing yesterday's list is doing
    // the thing the plan asked, and the record should say so.
    private async Task<ActionPlanTask> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        return await database.ActionPlanTasks
            .FirstOrDefaultAsync(
                task => task.Id == id && task.ActionPlan.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundException("That task was not found.");
    }

    private static ActionPlanTaskResponse Describe(ActionPlanTask task) =>
        new(
            task.Id.ToString(),
            task.Title,
            task.Description,
            task.IsCompleted,
            task.DueDate);
}
