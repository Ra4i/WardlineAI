using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Entities.RiskPrediction;
using WardlineAI.Api.Services.Chat;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Services;

public sealed class AiServiceClient(
    HttpClient httpClient, ILogger<AiServiceClient> logger, IOptions<AiServiceOptions> options)
{
    public const string ApiKeyHeader = "X-Api-Key";

    // One try plus one retry. Both calls below are idempotent (they read, score
    // and return; nothing is stored), which is the only reason a retry is safe.
    private const int MaxAttempts = 2;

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
            using var response = await PostWithOneRetryAsync("/predict-risk-ml", request, cancellationToken);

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

    // Null when the AI service could not answer; the caller then falls back
    // to a neutral tag and no tier, and CrisisKeywords still stands.
    public async Task<EmotionClassification?> ClassifyEmotionAsync(
        string message, CancellationToken cancellationToken = default)
    {
        var request = new ClassifyEmotionRequest(message);

        try
        {
            using var response = await PostWithOneRetryAsync("/classify-emotion", request, cancellationToken);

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

            // An older ai-service, or one that somehow omits the field, reads as
            // "none": the soft tier is an enhancement, and defaulting it on
            // would hand out check-in lines nobody asked for.
            return new EmotionClassification(result.Tag, result.CrisisTier ?? CrisisTiers.None);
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

    // Retries once, after a short pause, on a timeout, a transport failure or a
    // 5xx. A 4xx is the caller's mistake and is returned at once. When the retry
    // fails too, the transport exception propagates or the 5xx response is
    // returned, so the callers' existing handling (log, return null) still applies.
    private async Task<HttpResponseMessage> PostWithOneRetryAsync<T>(
        string path, T body, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            HttpResponseMessage response;

            try
            {
                response = await httpClient.PostAsJsonAsync(path, body, cancellationToken);
            }
            catch (Exception exception) when (
                attempt < MaxAttempts
                && (exception is HttpRequestException or TaskCanceledException)
                && !cancellationToken.IsCancellationRequested)
            {
                // TaskCanceledException is how HttpClient reports a timeout.
                logger.LogWarning(
                    "The AI service call to {Path} failed ({Reason}); retrying once.",
                    path,
                    exception.GetType().Name);

                await PauseBeforeRetryAsync(cancellationToken);

                continue;
            }

            if ((int)response.StatusCode >= 500 && attempt < MaxAttempts)
            {
                logger.LogWarning(
                    "The AI service answered {Path} with {StatusCode}; retrying once.",
                    path,
                    (int)response.StatusCode);

                response.Dispose();

                await PauseBeforeRetryAsync(cancellationToken);

                continue;
            }

            return response;
        }
    }

    private Task PauseBeforeRetryAsync(CancellationToken cancellationToken) =>
        Task.Delay(options.Value.RetryDelayMilliseconds, cancellationToken);
}

file sealed record ClassifyEmotionRequest([property: JsonPropertyName("message")] string Message);

file sealed record ClassifyEmotionResult(
    [property: JsonPropertyName("tag")] string Tag,
    [property: JsonPropertyName("confidence")] double Confidence,
    [property: JsonPropertyName("crisisTier")] string? CrisisTier = null);
