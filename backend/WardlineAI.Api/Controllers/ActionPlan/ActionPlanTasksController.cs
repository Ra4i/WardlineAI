using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.ActionPlan;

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
