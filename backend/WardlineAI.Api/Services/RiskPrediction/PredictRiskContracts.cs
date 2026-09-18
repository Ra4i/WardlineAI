using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskPrediction;

// The wire contract with the Python AI service's POST /predict-risk.
//
// The division of labour is the same as everywhere else this backend calls
// the AI service: over there decides what a bundle of diary, chat and task
// history means, this backend decides which rows go over and where the
// answer is stored. Nothing in this file contains a sentence anyone reads.

public sealed class PredictRiskRequest : IEquatable<PredictRiskRequest>
{
    [JsonPropertyName("diary")] public IReadOnlyList<PredictRiskDiaryEntry> Diary { get; init; }
    [JsonPropertyName("chat")] public IReadOnlyList<PredictRiskChatSignal> Chat { get; init; }
    [JsonPropertyName("tasks")] public IReadOnlyList<PredictRiskTaskSignal> Tasks { get; init; }

    public PredictRiskRequest(
        IReadOnlyList<PredictRiskDiaryEntry> diary,
        IReadOnlyList<PredictRiskChatSignal> chat,
        IReadOnlyList<PredictRiskTaskSignal> tasks)
    {
        Diary = diary;
        Chat = chat;
        Tasks = tasks;
    }

    public bool Equals(PredictRiskRequest? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<PredictRiskDiaryEntry>>.Default.Equals(Diary, other.Diary)
        && EqualityComparer<IReadOnlyList<PredictRiskChatSignal>>.Default.Equals(Chat, other.Chat)
        && EqualityComparer<IReadOnlyList<PredictRiskTaskSignal>>.Default.Equals(Tasks, other.Tasks);

    public override bool Equals(object? obj) => Equals(obj as PredictRiskRequest);

    public override int GetHashCode() => HashCode.Combine(Diary, Chat, Tasks);

    public override string ToString() =>
        $"PredictRiskRequest {{ Diary = {Diary}, Chat = {Chat}, Tasks = {Tasks} }}";

    public static bool operator ==(PredictRiskRequest? left, PredictRiskRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(PredictRiskRequest? left, PredictRiskRequest? right) => !(left == right);
}

// One diary entry's contribution to a forecast. Deliberately thinner than
// AnalyzeDiaryEntry: mood, whether the day was used, and what helped play no
// part in a prediction, so they are not sent here. The note is absent for the
// same reason it is absent from AnalyzeDiaryEntry — it is the diary's
// free-text half, and nothing analyses it.
public sealed class PredictRiskDiaryEntry : IEquatable<PredictRiskDiaryEntry>
{
    [JsonPropertyName("entryDate")] public DateOnly EntryDate { get; init; }
    [JsonPropertyName("craving")] public int Craving { get; init; }
    [JsonPropertyName("triggers")] public IReadOnlyList<string> Triggers { get; init; }

    public PredictRiskDiaryEntry(DateOnly entryDate, int craving, IReadOnlyList<string> triggers)
    {
        EntryDate = entryDate;
        Craving = craving;
        Triggers = triggers;
    }

    public bool Equals(PredictRiskDiaryEntry? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(EntryDate, other.EntryDate)
        && EqualityComparer<int>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(Triggers, other.Triggers);

    public override bool Equals(object? obj) => Equals(obj as PredictRiskDiaryEntry);

    public override int GetHashCode() => HashCode.Combine(EntryDate, Craving, Triggers);

    public override string ToString() =>
        $"PredictRiskDiaryEntry {{ EntryDate = {EntryDate}, Craving = {Craving}, Triggers = {Triggers} }}";

    public static bool operator ==(PredictRiskDiaryEntry? left, PredictRiskDiaryEntry? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(PredictRiskDiaryEntry? left, PredictRiskDiaryEntry? right) => !(left == right);
}

// One chat turn's emotion tag, on the day it was sent — TASK-019's taxonomy,
// read back from the stored Message row.
public sealed class PredictRiskChatSignal : IEquatable<PredictRiskChatSignal>
{
    [JsonPropertyName("entryDate")] public DateOnly EntryDate { get; init; }
    [JsonPropertyName("emotionTag")] public string EmotionTag { get; init; }

    public PredictRiskChatSignal(DateOnly entryDate, string emotionTag)
    {
        EntryDate = entryDate;
        EmotionTag = emotionTag;
    }

    public bool Equals(PredictRiskChatSignal? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(EntryDate, other.EntryDate)
        && EqualityComparer<string>.Default.Equals(EmotionTag, other.EmotionTag);

    public override bool Equals(object? obj) => Equals(obj as PredictRiskChatSignal);

    public override int GetHashCode() => HashCode.Combine(EntryDate, EmotionTag);

    public override string ToString() =>
        $"PredictRiskChatSignal {{ EntryDate = {EntryDate}, EmotionTag = {EmotionTag} }}";

    public static bool operator ==(PredictRiskChatSignal? left, PredictRiskChatSignal? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(PredictRiskChatSignal? left, PredictRiskChatSignal? right) => !(left == right);
}

// Whether one planned task was completed, on the day it was due.
public sealed class PredictRiskTaskSignal : IEquatable<PredictRiskTaskSignal>
{
    [JsonPropertyName("entryDate")] public DateOnly EntryDate { get; init; }
    [JsonPropertyName("completed")] public bool Completed { get; init; }

    public PredictRiskTaskSignal(DateOnly entryDate, bool completed)
    {
        EntryDate = entryDate;
        Completed = completed;
    }

    public bool Equals(PredictRiskTaskSignal? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(EntryDate, other.EntryDate)
        && EqualityComparer<bool>.Default.Equals(Completed, other.Completed);

    public override bool Equals(object? obj) => Equals(obj as PredictRiskTaskSignal);

    public override int GetHashCode() => HashCode.Combine(EntryDate, Completed);

    public override string ToString() =>
        $"PredictRiskTaskSignal {{ EntryDate = {EntryDate}, Completed = {Completed} }}";

    public static bool operator ==(PredictRiskTaskSignal? left, PredictRiskTaskSignal? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(PredictRiskTaskSignal? left, PredictRiskTaskSignal? right) => !(left == right);
}

// What the AI service made of the bundle.
public sealed class RiskPredictionResult : IEquatable<RiskPredictionResult>
{
    // "ok" or "not_enough_data" — see RiskPredictionStatuses. The AI
    // service's decision, because the threshold is its number.
    [JsonPropertyName("status")] public string Status { get; init; }

    [JsonPropertyName("entryCount")] public int EntryCount { get; init; }

    [JsonPropertyName("minimumEntries")] public int MinimumEntries { get; init; }

    [JsonPropertyName("predictions")] public IReadOnlyList<PredictedRisk> Predictions { get; init; }

    public RiskPredictionResult(string status, int entryCount, int minimumEntries, IReadOnlyList<PredictedRisk> predictions)
    {
        Status = status;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        Predictions = predictions;
    }

    public bool Equals(RiskPredictionResult? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<IReadOnlyList<PredictedRisk>>.Default.Equals(Predictions, other.Predictions);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictionResult);

    public override int GetHashCode() => HashCode.Combine(Status, EntryCount, MinimumEntries, Predictions);

    public override string ToString() =>
        $"RiskPredictionResult {{ Status = {Status}, EntryCount = {EntryCount}, MinimumEntries = {MinimumEntries}, Predictions = {Predictions} }}";

    public static bool operator ==(RiskPredictionResult? left, RiskPredictionResult? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictionResult? left, RiskPredictionResult? right) => !(left == right);
}

public sealed class PredictedRisk : IEquatable<PredictedRisk>
{
    [JsonPropertyName("kind")] public string Kind { get; init; }
    [JsonPropertyName("statement")] public string Statement { get; init; }
    [JsonPropertyName("strategy")] public string Strategy { get; init; }

    // How far past its threshold the correlation landed. Not stored — see
    // AnalyzedInsight.Strength for the same reasoning — but logged, so a
    // forecast that surprised someone can be explained afterwards.
    [JsonPropertyName("strength")] public double Strength { get; init; }

    public PredictedRisk(string kind, string statement, string strategy, double strength)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
        Strength = strength;
    }

    public bool Equals(PredictedRisk? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy)
        && EqualityComparer<double>.Default.Equals(Strength, other.Strength);

    public override bool Equals(object? obj) => Equals(obj as PredictedRisk);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy, Strength);

    public override string ToString() =>
        $"PredictedRisk {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy}, Strength = {Strength} }}";

    public static bool operator ==(PredictedRisk? left, PredictedRisk? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(PredictedRisk? left, PredictedRisk? right) => !(left == right);
}
