using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.ActionPlan;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;

// Grows an active plan by asking the AI service what should come next.
//
// The split, once more: this reads the history out of the rows, asks the AI
// service, and writes the answer back as more rows. It does not decide what the
// next tasks are, how hard they should be, or which of them repeat — all of
// that is the pure function in the AI service's app/adaptation.py, which is why
// that behaviour is tested over there without a scheduler in sight.
//
// Called from two places: the nightly job, and the on-demand trigger on the
// plans controller. They differ only in whether the interval between
// adaptations is enforced, so both go through the same method rather than each
// growing its own version of the rules.
public sealed class TaskAdaptationService(
    WardlineDbContext database,
    AiServiceClient aiService,
    IOptions<AdaptationOptions> options,
    TimeProvider clock,
    ILogger<TaskAdaptationService> logger)
{
    private readonly AdaptationOptions _options = options.Value;

    // Adapts one user's active plan and returns it, or null if they have none.
    //
    // The plan comes back whether or not it grew. Every reason not to append is
    // an ordinary state rather than a failure — the plan is already dated far
    // enough ahead, it was adapted an hour ago, the AI service is down — and
    // all of them leave the user with a working plan on their screen, which is
    // what the caller renders.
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

    // The nightly sweep. Returns how many plans actually grew.
    //
    // Plans are taken one at a time rather than in one transaction: a user
    // whose adaptation fails should not cost everyone else theirs, and a batch
    // appended to one plan is complete on its own.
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
                // Superseded or deleted between the sweep and now. Not a fault.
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
                // One plan's problem is not the rest of the night's. Logged with
                // the plan id so it can be reproduced through the on-demand
                // trigger rather than by waiting for tomorrow.
                logger.LogError(
                    exception, "Could not adapt plan {PlanId}. Continuing with the rest.", planId);
            }
        }

        return adapted;
    }

    // The plans a sweep should look at: active, not adapted recently, and not
    // already dated further ahead than their owner has got to.
    private async Task<List<Guid>> DuePlanIdsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var since = now.AddHours(-_options.MinimumHoursBetweenRuns);
        var horizon = Today(now).AddDays(_options.MaxHorizonDays);

        return await database.ActionPlans
            .Where(plan => plan.Status == ActionPlanStatuses.Active)
            .Where(plan => plan.LastAdaptedAt == null || plan.LastAdaptedAt < since)

            // A plan already dated past the horizon does not need more tasks; it
            // needs its owner to catch up. Expressed over the rows rather than a
            // stored column so it stays true as tasks are added and superseded.
            .Where(plan => !plan.Tasks.Any(task => task.DueDate > horizon))

            // Longest-neglected first, so a sweep that hits MaxPlansPerRun
            // starves nobody: whoever is cut off today is at the front tomorrow.
            .OrderBy(plan => plan.LastAdaptedAt == null ? 0 : 1)
            .ThenBy(plan => plan.LastAdaptedAt)
            .ThenBy(plan => plan.Id)
            .Take(_options.MaxPlansPerRun)
            .Select(plan => plan.Id)
            .ToListAsync(cancellationToken);
    }

    // Appends one batch to one plan. True if anything was actually appended.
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
            // Already grown today. Silent rather than logged: this is the
            // ordinary answer for most plans on most nights.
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

        // Mode decides who the tasks are written for. The same rule generation
        // follows: guessing would hand a parent tasks meant for their child.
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

        // An assessment that never scored has no level, and adapting toward a
        // level nobody measured would be a guess dressed as advice.
        if (!RiskLevels.IsScoredLevel(level))
        {
            logger.LogWarning(
                "Plan {PlanId} came from an unscored assessment; leaving it alone.", plan.Id);

            return false;
        }

        var history = await HistoryForAsync(plan.UserId, today, cancellationToken);

        var adapted = await aiService.AdaptTasksAsync(level, mode, history, cancellationToken);

        if (adapted is null)
        {
            // AiServiceClient has already logged why. LastAdaptedAt is
            // deliberately not stamped: nothing was appended, so tomorrow's
            // sweep should treat this plan as still owed a batch rather than as
            // one that has had its turn.
            return false;
        }

        // Dated from the day after the plan's last task rather than from today,
        // so a batch extends the plan instead of piling onto days that already
        // have something on them. A plan whose dates have all passed starts
        // again from today.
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

        // The one line that explains a plan changing under someone. Direction
        // and rate come straight from the AI service, so a user asking why
        // their tasks got easier can be answered from the logs.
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

    // The user's recent tasks, oldest first, across every plan they have had.
    //
    // Across plans on purpose: a second questionnaire supersedes a plan but does
    // not reset the person, and a fortnight of missed tasks is still the truest
    // thing known about what they can take on this week.
    //
    // Only tasks whose day has passed. A plan's unstarted days are not misses,
    // and counting them would report someone who is merely early as someone who
    // is failing — which is precisely the reading that makes the next batch
    // easier when it should not be.
    private async Task<List<TaskCompletionRecord>> HistoryForAsync(
        Guid userId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var rows = await database.ActionPlanTasks
            .Where(task => task.ActionPlan.UserId == userId)
            .Where(task => task.DueDate == null || task.DueDate <= today)

            // Newest first to take the window, then reversed below: the AI
            // service reads a history oldest first, and its notion of "most
            // recent" is the order of the list rather than any date in it.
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
