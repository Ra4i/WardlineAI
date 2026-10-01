using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.ActionPlan;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;

public sealed class TaskAdaptationService(
    WardlineDbContext database,
    IOptions<AdaptationOptions> options,
    TimeProvider clock,
    ILogger<TaskAdaptationService> logger)
{
    private readonly AdaptationOptions _options = options.Value;

    public async Task<ActionPlanEntity?> AdaptCurrentPlanAsync(
        Guid userId,
        bool ignoreInterval = false,
        CancellationToken cancellationToken = default)
    {
        var plan = await database.ActionPlans
            .Include(candidate => candidate.Tasks)
            .Where(candidate => candidate.UserId == userId
                && candidate.Status == ActionPlanStatuses.Active)
            .OrderByDescending(candidate => candidate.CreatedAt)
            .ThenByDescending(candidate => candidate.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (plan is null)
        {
            return null;
        }

        await AdaptAsync(plan, ignoreInterval, cancellationToken);

        return plan;
    }

    public async Task<int> AdaptDuePlansAsync(CancellationToken cancellationToken = default)
    {
        var due = await DuePlanIdsAsync(cancellationToken);

        logger.LogInformation("Adapting {PlanCount} plans.", due.Count);

        var adapted = 0;

        foreach (var planId in due)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var plan = await database.ActionPlans
                .Include(candidate => candidate.Tasks)
                .FirstOrDefaultAsync(candidate => candidate.Id == planId, cancellationToken);

            if (plan is null)
            {
                continue;
            }

            try
            {
                if (await AdaptAsync(plan, ignoreInterval: false, cancellationToken))
                {
                    adapted++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(
                    exception, "Could not adapt plan {PlanId}. Continuing with the rest.", planId);
            }
        }

        return adapted;
    }

    private async Task<List<Guid>> DuePlanIdsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var since = now.AddHours(-_options.MinimumHoursBetweenRuns);
        var horizon = Today(now).AddDays(_options.MaxHorizonDays);

        return await database.ActionPlans
            .Where(plan => plan.Status == ActionPlanStatuses.Active)
            .Where(plan => plan.LastAdaptedAt == null || plan.LastAdaptedAt < since)

            .Where(plan => !plan.Tasks.Any(task => task.DueDate > horizon))

            .OrderBy(plan => plan.LastAdaptedAt == null ? 0 : 1)
            .ThenBy(plan => plan.LastAdaptedAt)
            .ThenBy(plan => plan.Id)
            .Take(_options.MaxPlansPerRun)
            .Select(plan => plan.Id)
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> AdaptAsync(
        ActionPlanEntity plan,
        bool ignoreInterval,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = Today(now);

        if (!ignoreInterval
            && plan.LastAdaptedAt is { } last
            && last > now.AddHours(-_options.MinimumHoursBetweenRuns))
        {
            return false;
        }

        var horizon = today.AddDays(_options.MaxHorizonDays);

        if (plan.Tasks.Any(task => task.DueDate > horizon))
        {
            logger.LogDebug(
                "Plan {PlanId} is already dated past the horizon; leaving it alone.", plan.Id);

            return false;
        }

        var user = await database.Users
            .FirstOrDefaultAsync(row => row.Id == plan.UserId, cancellationToken);

        if (user?.Mode is not { } mode)
        {
            logger.LogWarning(
                "Plan {PlanId} belongs to a user with no mode; leaving it alone.", plan.Id);

            return false;
        }

        var level = await database.RiskAssessments
            .Where(assessment => assessment.Id == plan.RiskAssessmentId)
            .Select(assessment => assessment.RiskLevel)
            .FirstOrDefaultAsync(cancellationToken);

        if (!RiskLevels.IsScoredLevel(level))
        {
            logger.LogWarning(
                "Plan {PlanId} came from an unscored assessment; leaving it alone.", plan.Id);

            return false;
        }

        var history = await HistoryForAsync(plan.UserId, today, cancellationToken);

        var adapted = TaskAdaptationLogic.Adapt(history, level, mode);

        var furthest = plan.Tasks.Max(task => task.DueDate);

        var start = furthest is { } lastDue && lastDue >= today ? lastDue.AddDays(1) : today;

        foreach (var task in adapted.Tasks)
        {
            plan.Tasks.Add(new ActionPlanTask
            {
                ActionPlanId = plan.Id,
                Title = task.Title,
                Description = task.Description,
                TemplateId = task.TemplateId,
                Tag = task.Tag,
                IsCompleted = false,
                DueDate = start.AddDays(task.DayOffset),
            });
        }

        plan.LastAdaptedAt = now;
        plan.UpdatedAt = now;

        await database.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Adapted plan {PlanId}: {Direction} at a completion rate of {CompletionRate}, "
            + "{TaskCount} tasks appended from {StartDate}.",
            plan.Id,
            adapted.Direction,
            adapted.CompletionRate,
            adapted.Tasks.Count,
            start);

        return true;
    }

    internal async Task<List<TaskCompletionRecord>> HistoryForAsync(
        Guid userId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var rows = await database.ActionPlanTasks
            .Where(task => task.ActionPlan.UserId == userId)
            .Where(task => task.DueDate == null || task.DueDate <= today)

            .OrderByDescending(task => task.DueDate)
            .ThenByDescending(task => task.CreatedAt)
            .ThenByDescending(task => task.Id)
            .Take(_options.HistoryWindow)
            .Select(task => new TaskCompletionRecord(task.IsCompleted, task.TemplateId, task.Tag))
            .ToListAsync(cancellationToken);

        rows.Reverse();

        return rows;
    }

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
