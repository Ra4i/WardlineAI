using System.Text.Json.Serialization;
using WardlineAI.Api.Entities.RiskPrediction;
using WardlineAI.Api.Services.RiskPrediction;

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

    // Forecasts risk from a bundle of diary, chat and task history using the
    // trained model (TASK-036/042), or returns null if it could not be asked.
    //
    // Null rather than an exception, as with every other call this client
    // makes, and the consequence here is mild: the stored forecast stands
    // and the screen shows what it showed at the last nightly run. There is
    // deliberately no local fallback — a prediction this backend invented
    // would be a claim about a person's own days made by code that has
    // never looked at them, which is worse than showing nothing.
    public async Task<RiskPredictionResult?> PredictRiskAsync(
        IReadOnlyList<PredictRiskDiaryEntry> diary,
        IReadOnlyList<PredictRiskChatSignal> chat,
        IReadOnlyList<PredictRiskTaskSignal> tasks,
        CancellationToken cancellationToken = default)
    {
        var request = new PredictRiskRequest(diary, chat, tasks);

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/predict-risk-ml", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to predict risk with {StatusCode}. "
                    + "The stored forecast stands.",
                    (int)response.StatusCode);

                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<RiskPredictionResult>(cancellationToken);

            if (result is null || !RiskPredictionStatuses.IsKnown(result.Status))
            {
                // A status this backend does not recognise would otherwise be
                // written into the row and read back by a screen that has no
                // idea what to render for it.
                logger.LogError(
                    "The AI service returned an unusable risk prediction status '{Status}'. "
                    + "The stored forecast stands.",
                    result?.Status);

                return null;
            }

            if (result.Status == RiskPredictionStatuses.Ok
                && (!RiskPredictionCategories.IsKnown(result.Prediction)
                    || result.Confidence is null
                    || string.IsNullOrWhiteSpace(result.Strategy)))
            {
                // An "ok" reading is a promise of all three together — see
                // RiskPredictionResult's own header. Getting one without them
                // means something over there is wrong, so it is refused
                // rather than stored as a category nobody can act on.
                logger.LogError(
                    "The AI service returned an unusable risk prediction '{Prediction}'.",
                    result.Prediction);

                return null;
            }

            // Not-enough-data with no prediction attached is NOT an error
            // here, the same as an empty insight list is not one for diary
            // analysis: a diary too thin to forecast from is the ordinary
            // case for a new account.
            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(
                exception,
                "The AI service could not be reached to predict risk. The stored forecast stands.");

            return null;
        }
    }

    // Tags one message with the trained emotion classifier (TASK-034), or
    // null if it could not be classified. Null rather than an exception, as
    // with every other call this client makes — ChatTurnOrchestrator's job
    // on a null is to fall back to a neutral tag (and so the neutral
    // dialogue response bank) rather than let a raw exception stop the turn
    // before a reply is even selected.
    public async Task<string?> ClassifyEmotionAsync(string message, CancellationToken cancellationToken = default)
    {
        var request = new ClassifyEmotionRequest(message);

        try
        {
            using var response = await httpClient.PostAsJsonAsync("/classify-emotion", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "The AI service refused to classify a message's emotion with {StatusCode}.",
                    (int)response.StatusCode);

                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<ClassifyEmotionResult>(cancellationToken);

            if (result is null || string.IsNullOrWhiteSpace(result.Tag))
            {
                logger.LogError("The AI service returned an unusable emotion classification.");

                return null;
            }

            return result.Tag;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            logger.LogError(exception, "The AI service could not be reached to classify a message's emotion.");

            return null;
        }
    }
}

file sealed record ClassifyEmotionRequest([property: JsonPropertyName("message")] string Message);

file sealed record ClassifyEmotionResult(
    [property: JsonPropertyName("tag")] string Tag,
    [property: JsonPropertyName("confidence")] double Confidence);
