using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

namespace WardlineAI.Api.Controllers.ActionPlan;

// Generates and serves action plans.
//
// The split: the Python AI service decides what a plan contains, this
// controller decides how it is stored. Nothing here writes a task title, with
// the single deliberate exception of FallbackPlan, which exists so a failure
// over there cannot leave a user staring at an empty screen.
[ApiController]
[Route("action-plans")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class ActionPlansController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    AiServiceClient aiService,
    ScoringService scoring,
    TaskAdaptationService adaptation,
    ILogger<ActionPlansController> logger) : ControllerBase
{
    // Generates the plan for a scored assessment and stores it.
    //
    // Idempotent per assessment: asking twice returns the plan that already
    // exists rather than generating a second one, so a client that retries — or
    // a user who taps twice — does not end up with two plans for one
    // questionnaire.
    [HttpPost("generate/{riskAssessmentId:guid}")]
    [ProducesResponseType<ActionPlanResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ActionPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Generate(Guid riskAssessmentId, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var assessment = await database.RiskAssessments
            .FirstOrDefaultAsync(
                row => row.Id == riskAssessmentId && row.UserId == userId,
                cancellationToken)

            // Scoped to the caller's own assessments, and a 404 rather than a
            // 403 for anyone else's — whether an id exists is not something to
            // confirm to someone who cannot read it.
            ?? throw new NotFoundException("That assessment was not found.");

        var existing = await LoadPlanAsync(
            plan => plan.RiskAssessmentId == assessment.Id, cancellationToken);

        if (existing is not null)
        {
            return Ok(Describe(existing));
        }

        // An unscored assessment has no level, and a plan built from a level
        // nobody measured would be a guess dressed as advice.
        if (!RiskLevels.IsScoredLevel(assessment.RiskLevel))
        {
            throw new ValidationException(
                "That assessment has not been scored yet, so there is nothing to build a plan from.");
        }

        var user = await database.Users.FirstAsync(row => row.Id == userId, cancellationToken);

        // Mode decides who the plan is written for — the young person, a
        // parent, or a friend. Without one there is no way to know, and
        // guessing would hand a parent tasks meant for their child.
        if (user.Mode is not { } mode)
        {
            throw new ValidationException("Choose a mode before generating a plan.");
        }

        var generated = await aiService.GeneratePlanAsync(
            assessment.RiskLevel,
            mode,
            BreakdownFor(assessment),
            cancellationToken);

        var source = generated is null ? ActionPlanSources.Fallback : ActionPlanSources.AiService;

        if (generated is null)
        {
            // AiServiceClient has already logged why. This records the
            // consequence: a user received the built-in set rather than a plan
            // chosen for them.
            logger.LogWarning(
                "Falling back to the built-in plan for assessment {AssessmentId}.",
                assessment.Id);

            generated = FallbackPlan.For(assessment.RiskLevel, mode);
        }

        var stored = await StoreAsync(assessment, userId, generated, source, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, Describe(stored));
    }

    // The plan the user is working through, or 404 if they have none yet.
    [HttpGet("current")]
    [ProducesResponseType<ActionPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var plan = await LoadPlanAsync(
            candidate => candidate.UserId == userId
                && candidate.Status == ActionPlanStatuses.Active,
            cancellationToken)
            ?? throw new NotFoundException("You do not have a plan yet.");

        return Ok(Describe(plan));
    }

    // Grows the current plan now, rather than waiting for tonight's sweep.
    //
    // The whole plan comes back, not just the new tasks, so the screen has one
    // thing to render either way. It is also the honest shape for an endpoint
    // that may legitimately add nothing: the plan is already dated a week
    // ahead, or the AI service is unavailable and the existing tasks stand. A
    // user is owed a working list, not an error about a background feature.
    [HttpPost("current/adapt")]
    [ProducesResponseType<ActionPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Adapt(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // ignoreInterval: someone who asked for this is not the nightly sweep
        // coming round twice, and refusing them because a job ran at 3am would
        // be enforcing a rule that exists to pace a scheduler, not a person.
        var plan = await adaptation.AdaptCurrentPlanAsync(
            userId, ignoreInterval: true, cancellationToken)
            ?? throw new NotFoundException("You do not have a plan yet.");

        // Reloaded rather than described from the tracked instance, so the
        // response is ordered by the same query GET /action-plans/current uses.
        var reloaded = await LoadPlanAsync(candidate => candidate.Id == plan.Id, cancellationToken);

        return Ok(Describe(reloaded!));
    }

    // One action_plans row, plus one action_plan_tasks row per task — never a
    // single blob. The rows are the point: TASK-013 marks them complete and
    // adapts them individually, which a serialised list could not support.
    //
    // The generated document is kept whole on the plan's structure column
    // alongside them, so what the AI service produced (its tags, the dimension
    // behind each task, the level it planned for) survives even though the task
    // rows carry only what the user needs to see.
    private async Task<ActionPlanEntity> StoreAsync(
        RiskAssessmentEntity assessment,
        Guid userId,
        GeneratedPlan generated,
        string source,
        CancellationToken cancellationToken)
    {
        // One active plan at a time, so "current" has a single answer.
        await database.ActionPlans
            .Where(plan => plan.UserId == userId && plan.Status == ActionPlanStatuses.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(plan => plan.Status, ActionPlanStatuses.Superseded)
                    .SetProperty(plan => plan.UpdatedAt, DateTimeOffset.UtcNow),
                cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var plan = new ActionPlanEntity
        {
            RiskAssessmentId = assessment.Id,
            UserId = userId,
            Title = generated.Title,
            Status = ActionPlanStatuses.Active,
            Structure = JsonSerializer.Serialize(new { source, plan = generated }),
            Tasks =
            [
                .. generated.Tasks.Select(task => new ActionPlanTask
                {
                    Title = task.Title,
                    Description = task.Description,

                    // Carried onto the row so adaptation can read what someone
                    // completed rather than infer it from a title that may have
                    // been reworded since.
                    TemplateId = task.TemplateId,
                    Tag = task.Tag,

                    IsCompleted = false,

                    // A day offset becomes a real date once, here, rather than
                    // being recomputed on every read against a different
                    // "today" than the plan was made for.
                    DueDate = today.AddDays(task.DayOffset),
                }),
            ],
        };

        database.ActionPlans.Add(plan);
        await database.SaveChangesAsync(cancellationToken);

        return plan;
    }

    // The scoring breakdown, which is what makes two plans at the same level
    // differ according to what each person actually reported.
    //
    // It is not stored on the row, so it is recomputed here rather than read
    // back. That is deliberate: ScoringService is deterministic, so asking
    // again reproduces exactly the numbers the user was scored on, without
    // this controller having to persist a second copy that could drift from
    // the one on the assessment row.
    //
    // An empty breakdown is a fine outcome: the plan is still built from the
    // level and mode, just without personalisation. Failing the whole request
    // because the optional part was unavailable would be the wrong trade.
    private IReadOnlyDictionary<string, RiskScoreDimension> BreakdownFor(RiskAssessmentEntity assessment)
    {
        var empty = new Dictionary<string, RiskScoreDimension>(StringComparer.Ordinal);

        try
        {
            var answers = AssessmentAnswers.FromJson(assessment.Answers).Answers;

            return scoring.Score(answers).Breakdown ?? empty;
        }
        catch (Exception exception)
        {
            // Unreadable stored answers, or an answer set ScoringService
            // cannot interpret — neither should happen for a row this
            // backend itself validated and scored at submission time, but
            // this is logged rather than thrown: the user still gets a plan,
            // and a broken row is a problem for whoever reads the logs, not
            // for them.
            logger.LogError(
                exception,
                "Could not recompute the scoring breakdown for assessment {AssessmentId}; "
                + "generating a plan without personalisation.",
                assessment.Id);

            return empty;
        }
    }

    private Task<ActionPlanEntity?> LoadPlanAsync(
        System.Linq.Expressions.Expression<Func<ActionPlanEntity, bool>> predicate,
        CancellationToken cancellationToken) =>
        database.ActionPlans
            .Include(plan => plan.Tasks)
            .Where(predicate)
            .OrderByDescending(plan => plan.CreatedAt)
            .ThenByDescending(plan => plan.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private static ActionPlanResponse Describe(ActionPlanEntity plan) =>
        new(
            plan.Id.ToString(),
            plan.Title,
            plan.Status,
            plan.RiskAssessmentId.ToString(),
            plan.CreatedAt,
            [
                // Ordered by the day they are for, so the list opens with
                // today. Ties broken by title to keep the order total.
                .. plan.Tasks
                    .OrderBy(task => task.DueDate)
                    .ThenBy(task => task.Title, StringComparer.Ordinal)
                    .Select(task => new ActionPlanTaskResponse(
                        task.Id.ToString(),
                        task.Title,
                        task.Description,
                        task.IsCompleted,
                        task.DueDate)),
            ]);
}
