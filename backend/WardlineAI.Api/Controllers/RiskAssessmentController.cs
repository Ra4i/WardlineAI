using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers;

// Serves the questionnaire and stores completed runs. Scoring it is TASK-011's
// job, in the Python AI service — nothing here interprets an answer.
[ApiController]
[Route("risk-assessment")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class RiskAssessmentController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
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

        // An empty bank would otherwise accept an empty submission and store a
        // completed assessment measuring nothing.
        if (questions.Count == 0)
        {
            throw new ValidationException("The questionnaire has no active questions.");
        }

        var answers = Validate(request, questions);

        var assessment = new RiskAssessment
        {
            UserId = userId,

            // Not scored yet, and not pretending otherwise — see RiskLevels.
            RiskLevel = RiskLevels.Pending,
            Score = null,
            Answers = new AssessmentAnswers { Answers = answers }.ToJson(),
            AssessedAt = DateTimeOffset.UtcNow,
        };

        database.RiskAssessments.Add(assessment);
        await database.SaveChangesAsync(cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            new RiskAssessmentSubmittedResponse(assessment.Id.ToString()));
    }

    // Every active question answered exactly once, with a value that question
    // actually offers. Anything else is a 400 rather than a stored row: a
    // half-answered assessment is not a smaller assessment, it is one the
    // scoring service cannot interpret.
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

            // Two answers to one question: there is no rule for picking a
            // winner, so refuse rather than invent one.
            if (!byQuestion.TryAdd(questionId, value))
            {
                throw new ValidationException($"Question {questionId} was answered more than once.");
            }
        }

        var known = questions.Select(question => question.Id).ToHashSet();

        // Answers to questions that are not in the active set — retired, or
        // never existed. Refused rather than dropped, because silently ignoring
        // them would hide a client that is working from a stale question set.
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

        // Built in the questionnaire's own order rather than the order the
        // client happened to post them in, so the stored document reads the way
        // the questionnaire does.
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

    // A question with no readable options cannot be answered, so it is not
    // offered — and, because submission validates against this same list, not
    // required either.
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
