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

[ApiController]
[Route("action-plans")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class ActionPlansController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    ScoringService scoring,
    PlanGeneratorService planGenerator,
    TaskAdaptationService adaptation,
    ILogger<ActionPlansController> logger) : ControllerBase
{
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

            ?? throw new NotFoundException("That assessment was not found.");

        var existing = await LoadPlanAsync(
            plan => plan.RiskAssessmentId == assessment.Id, cancellationToken);

        if (existing is not null)
        {
            return Ok(Describe(existing));
        }

        if (!RiskLevels.IsScoredLevel(assessment.RiskLevel))
        {
            throw new ValidationException(
                "That assessment has not been scored yet, so there is nothing to build a plan from.");
        }

        var user = await database.Users.FirstAsync(row => row.Id == userId, cancellationToken);

        if (user.Mode is not { } mode)
        {
            throw new ValidationException("Choose a mode before generating a plan.");
        }

        var generated = planGenerator.Generate(assessment.RiskLevel, mode, BreakdownFor(assessment));

        var stored = await StoreAsync(assessment, userId, generated, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, Describe(stored));
    }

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

    [HttpPost("current/adapt")]
    [ProducesResponseType<ActionPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Adapt(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var plan = await adaptation.AdaptCurrentPlanAsync(
            userId, ignoreInterval: true, cancellationToken)
            ?? throw new NotFoundException("You do not have a plan yet.");

        var reloaded = await LoadPlanAsync(candidate => candidate.Id == plan.Id, cancellationToken);

        return Ok(Describe(reloaded!));
    }

    private async Task<ActionPlanEntity> StoreAsync(
        RiskAssessmentEntity assessment,
        Guid userId,
        GeneratedPlan generated,
        CancellationToken cancellationToken)
    {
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
            Structure = JsonSerializer.Serialize(generated),
            Tasks =
            [
                .. generated.Tasks.Select(task => new ActionPlanTask
                {
                    Title = task.Title,
                    Description = task.Description,

                    TemplateId = task.TemplateId,
                    Tag = task.Tag,

                    IsCompleted = false,

                    DueDate = today.AddDays(task.DayOffset),
                }),
            ],
        };

        database.ActionPlans.Add(plan);
        await database.SaveChangesAsync(cancellationToken);

        return plan;
    }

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
