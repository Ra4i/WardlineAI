using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskPrediction;

public sealed record PredictRiskRequest(
    [property: JsonPropertyName("diary")] IReadOnlyList<PredictRiskDiaryEntry> Diary,
    [property: JsonPropertyName("chat")] IReadOnlyList<PredictRiskChatSignal> Chat,
    [property: JsonPropertyName("tasks")] IReadOnlyList<PredictRiskTaskSignal> Tasks);

public sealed record PredictRiskDiaryEntry(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday);

public sealed record PredictRiskChatSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("emotionTag")] string EmotionTag);

public sealed record PredictRiskTaskSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("completed")] bool Completed);

public sealed record RiskPredictionResult(
    [property: JsonPropertyName("status")] string Status,

    [property: JsonPropertyName("daysProvided")] int DaysProvided,
    [property: JsonPropertyName("minimumDays")] int MinimumDays,

    [property: JsonPropertyName("prediction")] string? Prediction,
    [property: JsonPropertyName("confidence")] double? Confidence,
    [property: JsonPropertyName("strategy")] string? Strategy);
