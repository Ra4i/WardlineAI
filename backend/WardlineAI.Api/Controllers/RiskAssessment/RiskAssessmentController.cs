using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

namespace WardlineAI.Api.Controllers.RiskAssessment;

[ApiController]
[Route("risk-assessment")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class RiskAssessmentController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    ScoringService scoring,
    GamificationService gamification,
    ILogger<RiskAssessmentController> logger) : ControllerBase
{
    [HttpGet("questions")]
    [ProducesResponseType<RiskAssessmentQuestionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetQuestions(CancellationToken cancellationToken)
    {
        var questions = await LoadActiveQuestionsAsync(cancellationToken);

        return Ok(new RiskAssessmentQuestionsResponse(
        [
            .. questions.Select(question => new QuestionResponse(
                question.Id.ToString(),
                RiskDimensions.ToWire(question.Dimension),
                question.Prompt,
                question.Kind,
                [.. question.Options.Select(option => new QuestionOptionResponse(option.Value, option.Label))])),
        ]));
    }

    [HttpPost("submit")]
    [ProducesResponseType<RiskAssessmentSubmittedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Submit(
        [FromBody] SubmitRiskAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var questions = await LoadActiveQuestionsAsync(cancellationToken);

        if (questions.Count == 0)
        {
            throw new ValidationException("The questionnaire has no active questions.");
        }

        var answers = Validate(request, questions);

        var score = scoring.Score(answers);

        var assessment = new RiskAssessmentEntity
        {
            UserId = userId,
            RiskLevel = score.Level,
            Score = score.Score,
            Answers = new AssessmentAnswers { Answers = answers }.ToJson(),
            AssessedAt = DateTimeOffset.UtcNow,
        };

        database.RiskAssessments.Add(assessment);

        await database.SaveChangesAsync(cancellationToken);

        try
        {
            await gamification.AwardPointsAsync(
                userId, GamificationPointValues.AssessmentCompleted, cancellationToken);
            await gamification.EvaluateBadgesAsync(userId, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Gamification update failed after a submission for user {UserId}.", userId);
        }

        return StatusCode(StatusCodes.Status201Created, Describe(assessment));
    }

    [HttpPost("{id:guid}/score")]
    [ProducesResponseType<RiskAssessmentSubmittedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Score(Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var assessment = await database.RiskAssessments
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.UserId == userId,
                cancellationToken)

            ?? throw new NotFoundException("That assessment was not found.");

        return Ok(Describe(assessment));
    }

    private static bool IsScored(RiskAssessmentEntity assessment) =>
        assessment.Score is not null && RiskLevels.IsScoredLevel(assessment.RiskLevel);

    private static RiskAssessmentSubmittedResponse Describe(RiskAssessmentEntity assessment)
    {
        var scored = IsScored(assessment);

        return new RiskAssessmentSubmittedResponse(
            assessment.Id.ToString(),
            scored,

            scored ? assessment.Score : null,
            scored ? assessment.RiskLevel : null);
    }

    private static List<StoredAnswer> Validate(
        SubmitRiskAssessmentRequest request,
        IReadOnlyList<RiskAssessmentQuestion> questions)
    {
        var submitted = request.Answers ?? [];

        var byQuestion = new Dictionary<Guid, int>();

        foreach (var answer in submitted)
        {
            if (!Guid.TryParse(answer.QuestionId, out var questionId))
            {
                throw new ValidationException($"'{answer.QuestionId}' is not a valid question id.");
            }

            if (answer.Value is not { } value)
            {
                throw new ValidationException($"Question {questionId} has no answer value.");
            }

            if (!byQuestion.TryAdd(questionId, value))
            {
                throw new ValidationException($"Question {questionId} was answered more than once.");
            }
        }

        var known = questions.Select(question => question.Id).ToHashSet();

        var unknown = byQuestion.Keys.Where(id => !known.Contains(id)).ToList();
        if (unknown.Count > 0)
        {
            throw new ValidationException(
                $"These questions are not part of the current questionnaire: {string.Join(", ", unknown)}.");
        }

        var missing = questions.Where(question => !byQuestion.ContainsKey(question.Id)).ToList();
        if (missing.Count > 0)
        {
            throw new ValidationException(
                $"These questions were not answered: {string.Join(", ", missing.Select(question => question.Id))}.");
        }

        var answers = new List<StoredAnswer>(questions.Count);

        foreach (var question in questions)
        {
            var value = byQuestion[question.Id];

            if (question.Options.FirstOrDefault(option => option.Value == value) is not { } option)
            {
                throw new ValidationException(
                    $"{value} is not one of the answers offered for question {question.Id}.");
            }

            answers.Add(new StoredAnswer(
                question.Id.ToString(),
                RiskDimensions.ToWire(question.Dimension),
                option.Value,
                option.Label));
        }

        return answers;
    }

    private async Task<IReadOnlyList<RiskAssessmentQuestion>> LoadActiveQuestionsAsync(
        CancellationToken cancellationToken)
    {
        var questions = await database.RiskAssessmentQuestions
            .Where(question => question.IsActive)
            .OrderBy(question => question.DisplayOrder)
            .ThenBy(question => question.Id)
            .ToListAsync(cancellationToken);

        return [.. questions.Where(question => question.Options.Count > 0)];
    }
}
