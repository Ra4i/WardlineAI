using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskPrediction;

// The wire contract with the Python AI service's POST /predict-risk.
//
// The division of labour is the same as everywhere else this backend calls
// the AI service: over there decides what a bundle of diary, chat and task
// history means, this backend decides which rows go over and where the
// answer is stored. Nothing in this file contains a sentence anyone reads.

public sealed record PredictRiskRequest(
    [property: JsonPropertyName("diary")] IReadOnlyList<PredictRiskDiaryEntry> Diary,
    [property: JsonPropertyName("chat")] IReadOnlyList<PredictRiskChatSignal> Chat,
    [property: JsonPropertyName("tasks")] IReadOnlyList<PredictRiskTaskSignal> Tasks);

// One diary entry's contribution to a forecast. Deliberately thinner than
// AnalyzeDiaryEntry: mood, whether the day was used, and what helped play no
// part in a prediction, so they are not sent here. The note is absent for the
// same reason it is absent from AnalyzeDiaryEntry — it is the diary's
// free-text half, and nothing analyses it.
public sealed record PredictRiskDiaryEntry(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("triggers")] IReadOnlyList<string> Triggers);

// One chat turn's emotion tag, on the day it was sent — TASK-019's taxonomy,
// read back from the stored Message row.
public sealed record PredictRiskChatSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("emotionTag")] string EmotionTag);

// Whether one planned task was completed, on the day it was due.
public sealed record PredictRiskTaskSignal(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("completed")] bool Completed);

// What the AI service made of the bundle.
public sealed record RiskPredictionResult(
    // "ok" or "not_enough_data" — see RiskPredictionStatuses. The AI
    // service's decision, because the threshold is its number.
    [property: JsonPropertyName("status")] string Status,

    [property: JsonPropertyName("entryCount")] int EntryCount,

    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,

    [property: JsonPropertyName("predictions")] IReadOnlyList<PredictedRisk> Predictions);

public sealed record PredictedRisk(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy,

    // How far past its threshold the correlation landed. Not stored — see
    // AnalyzedInsight.Strength for the same reasoning — but logged, so a
    // forecast that surprised someone can be explained afterwards.
    [property: JsonPropertyName("strength")] double Strength);
