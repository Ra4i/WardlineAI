using System.Net.Http.Json;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Services;

// Typed client for the Python AI service. Registered through
// IHttpClientFactory — never construct an HttpClient directly.
public sealed class AiServiceClient(HttpClient httpClient, ILogger<AiServiceClient> logger)
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    // Scores a completed questionnaire, or returns null if it could not be
    // scored right now.
    //
    // Null rather than an exception because the caller's job is to keep the
    // submission working: the answers are already stored, and a scoring service
    // that is down must leave the assessment visibly pending rather than fail
    // the request the user is waiting on. Everything that went wrong is logged
    // here so "pending" is never a silent outcome.
    public async Task<RiskScoreResult?> ScoreRiskAsync(
        IReadOnlyList<StoredAnswer> answers,
        CancellationToken cancellationToken = default)
    {
        var request = new ScoreRiskRequest(
        [
            .. answers.Select(answer => new ScoreRiskAnswer(
                answer.QuestionId,
                answer.Dimension,
                answer.Value,
                answer.Label)),
        ]);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/score-risk", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // A 422 means the answers themselves cannot be scored — an
                // unknown dimension, a value outside the scale it knows. That
                // will fail identically on every retry, so it is logged as the
                // different problem it is.
                logger.LogError(
                    "The AI service refused to score an assessment with {StatusCode}. "
                    + "The assessment stays pending.",
                    (int)response.StatusCode);

                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<RiskScoreResult>(cancellationToken);

            if (result is null || !RiskLevels.IsScoredLevel(result.Level))
            {
                // A level this backend does not recognise would otherwise be
                // written straight into risk_level and read back later as a
                // clinical judgement nobody here can interpret.
                logger.LogError(
                    "The AI service returned an unusable risk level '{Level}'. "
                    + "The assessment stays pending.",
                    result?.Level);

                return null;
            }

            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // Unreachable, refused, or slower than the configured timeout.
            // TaskCanceledException covers the timeout; a genuine caller
            // cancellation is rethrown below rather than logged as a fault.
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to score an assessment. "
                + "The assessment stays pending.");

            return null;
        }
    }
}
