using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskPrediction;

// The wire contract with the Python AI service's POST /predict-risk-ml.
//
// The division of labour is the same as everywhere else this backend calls
// the AI service: over there decides what a bundle of diary, chat and task
// history means, this backend decides which rows go over and where the
// answer is stored. Nothing in this file contains a sentence anyone reads.

public sealed record PredictRiskRequest(
    [property: JsonPropertyName("diary")] IReadOnlyList<PredictRiskDiaryEntry> Diary,
    [property: JsonPropertyName("chat")] IReadOnlyList<PredictRiskChatSignal> Chat,
    [property: JsonPropertyName("tasks")] IReadOnlyList<PredictRiskTaskSignal> Tasks);

// One diary entry's contribution to a forecast — the trained model's own
// feature set (see app/risk_predictor_labels.build_features): mood, craving
// and whether the day was used, all three required. Triggers play no part
// here — that was the rule-based predictor's own signal — and the note is
// absent for the same reason it is absent everywhere else this backend talks
// to the AI service: it is the diary's free-text half, and nothing analyses
// it.
public sealed record PredictRiskDiaryEntry(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday);

// One chat turn's emotion tag, on the day it was sent — TASK-019's taxonomy,
// read back from the stored Message row.
public sealed record PredictRiskChatSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("emotionTag")] string EmotionTag);

// Whether one planned task was completed, on the day it was due.
public sealed record PredictRiskTaskSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("completed")] bool Completed);

// What the trained model made of the bundle — a single classification, not a
// list: see RiskPredictions' own header for why this shape differs from
// DiaryAnalysis/DiaryInsightsAnalyzer's several-independent-detectors one.
//
// Prediction, Confidence and Strategy are only ever set together, and only
// when Status is RiskPredictionStatuses.Ok — a thin diary history gets none
// of the three rather than a low-confidence guess dressed up as one, exactly
// mirroring app/risk_predictor.RiskAssessment.as_dict()'s own conditional
// inclusion (the AI service omits the three keys entirely rather than
// sending them as null, but System.Text.Json leaves an absent property at
// its default either way, so the two are indistinguishable here).
public sealed record RiskPredictionResult(
    // "ok" or "not_enough_data" — see RiskPredictionStatuses. The AI
    // service's decision, because the threshold is its number.
    [property: JsonPropertyName("status")] string Status,

    [property: JsonPropertyName("daysProvided")] int DaysProvided,
    [property: JsonPropertyName("minimumDays")] int MinimumDays,

    // One of RiskPredictionCategories.
    [property: JsonPropertyName("prediction")] string? Prediction,
    [property: JsonPropertyName("confidence")] double? Confidence,
    [property: JsonPropertyName("strategy")] string? Strategy);
