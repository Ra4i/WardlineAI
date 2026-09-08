using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Gamification;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

namespace WardlineAI.Api.Controllers.RiskAssessment;

// Serves the questionnaire, stores completed runs, and has them scored.
//
// The scoring method itself lives in the Python AI service: nothing here
// interprets an answer or decides what a level means. This controller forwards
// the stored answers, writes back what comes out, and — when the service cannot
// be reached — leaves the assessment visibly pending rather than guessing.
[ApiController]
[Route("risk-assessment")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class RiskAssessmentController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    AiServiceClient aiService,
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

        // An empty bank would otherwise accept an empty submission and store a
        // completed assessment measuring nothing.
        if (questions.Count == 0)
        {
            throw new ValidationException("The questionnaire has no active questions.");
        }

        var answers = Validate(request, questions);

        var assessment = new RiskAssessmentEntity
        {
            UserId = userId,

            // Not scored yet, and not pretending otherwise — see RiskLevels.
            RiskLevel = RiskLevels.Pending,
            Score = null,
            Answers = new AssessmentAnswers { Answers = answers }.ToJson(),
            AssessedAt = DateTimeOffset.UtcNow,
        };

        database.RiskAssessments.Add(assessment);

        // Saved before scoring, and in its own call: the answers are the thing
        // the user spent ten minutes on, and they must survive an AI service
        // that is down. Scoring is an enrichment of a row that already exists.
        await database.SaveChangesAsync(cancellationToken);

        await TryScoreAsync(assessment, answers, cancellationToken);

        // TASK-026, best-effort: completing the questionnaire is what earns
        // the points, regardless of whether the AI service could score it —
        // a scoring outage must never cost someone the points for the ten
        // minutes they just spent.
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

    // Scores an assessment that is still pending — the retry behind the
    // client's "score not ready" state.
    //
    // Separate from submit because a submission must never be repeated to get a
    // score: re-posting the questionnaire would store a second row measuring
    // the same ten minutes.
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

            // Scoped to the caller's own assessments, and a 404 rather than a
            // 403 for anyone else's: whether an id exists is not something to
            // confirm to someone who cannot read it.
            ?? throw new NotFoundException("That assessment was not found.");

        // Already scored: return what is stored rather than scoring again. The
        // method is deterministic, so a second run would only overwrite a value
        // with itself — and a stored score is a record of what the user was
        // told, which a later change to the weights must not silently rewrite.
        if (!IsScored(assessment))
        {
            await TryScoreAsync(
                assessment, AssessmentAnswers.FromJson(assessment.Answers).Answers, cancellationToken);
        }

        return Ok(Describe(assessment));
    }

    // Best-effort by design. A failure here is logged by AiServiceClient and
    // leaves the row at RiskLevels.Pending, which is what the client shows a
    // retry for. It never throws: the submission the user is waiting on has
    // already succeeded.
    private async Task TryScoreAsync(
        RiskAssessmentEntity assessment,
        IReadOnlyList<StoredAnswer> answers,
        CancellationToken cancellationToken)
    {
        if (await aiService.ScoreRiskAsync(answers, cancellationToken) is not { } score)
        {
            return;
        }

        assessment.Score = score.Score;
        assessment.RiskLevel = score.Level;

        await database.SaveChangesAsync(cancellationToken);
    }

    private static bool IsScored(RiskAssessmentEntity assessment) =>
        assessment.Score is not null && RiskLevels.IsScoredLevel(assessment.RiskLevel);

    private static RiskAssessmentSubmittedResponse Describe(RiskAssessmentEntity assessment)
    {
        var scored = IsScored(assessment);

        return new RiskAssessmentSubmittedResponse(
            assessment.Id.ToString(),
            scored,

            // Null unless genuinely scored, so a pending assessment cannot be
            // read as a score of zero at low risk.
            scored ? assessment.Score : null,
            scored ? assessment.RiskLevel : null);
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
