using System.Text.Json.Serialization;
using WardlineAI.Api.Entities.RiskPrediction;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Services;

public sealed class AiServiceClient(HttpClient httpClient, ILogger<AiServiceClient> logger)
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<RiskPredictionResult?> PredictRiskAsync(
        IReadOnlyList<PredictRiskDiaryEntry> diary,
        IReadOnlyList<PredictRiskChatSignal> chat,
        IReadOnlyList<PredictRiskTaskSignal> tasks,
        CancellationToken cancellationToken = default)
    {
        // Null means "no usable answer": callers keep the last stored forecast
        // instead of failing, so a flaky ai-service never breaks the app.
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
                logger.LogError(
                    "The AI service returned an unusable risk prediction status '{Status}'. "
                    + "The stored forecast stands.",
                    result?.Status);

                return null;
            }

            // Validate the payload here so nothing malformed reaches the database.
            if (result.Status == RiskPredictionStatuses.Ok
                && (!RiskPredictionCategories.IsKnown(result.Prediction)
                    || result.Confidence is null
                    || string.IsNullOrWhiteSpace(result.Strategy)))
            {
                logger.LogError(
                    "The AI service returned an unusable risk prediction '{Prediction}'.",
                    result.Prediction);

                return null;
            }

            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // TaskCanceledException is also how HttpClient reports a timeout;
            // only rethrow when the caller actually cancelled.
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
