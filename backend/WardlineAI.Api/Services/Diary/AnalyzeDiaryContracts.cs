using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.Diary;

// The wire contract with the Python AI service's POST /analyze-diary.
//
// The division of labour is the same as it is everywhere else: over there
// decides what a fortnight of diary means, this backend decides which rows go
// over and where the answer is stored. Nothing in this file contains a sentence
// anyone reads.

public sealed class AnalyzeDiaryRequest : IEquatable<AnalyzeDiaryRequest>
{
    // The trailing window, as stored. Order does not matter — the AI service
    // sorts by date itself — so these go over in the order the query returned
    // them rather than being reordered here for a service that will not use it.
    [JsonPropertyName("entries")] public IReadOnlyList<AnalyzeDiaryEntry> Entries { get; init; }

    public AnalyzeDiaryRequest(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        Entries = entries;
    }

    public bool Equals(AnalyzeDiaryRequest? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<AnalyzeDiaryEntry>>.Default.Equals(Entries, other.Entries);

    public override bool Equals(object? obj) => Equals(obj as AnalyzeDiaryRequest);

    public override int GetHashCode() => HashCode.Combine(Entries);

    public override string ToString() =>
        $"AnalyzeDiaryRequest {{ Entries = {Entries} }}";

    public static bool operator ==(AnalyzeDiaryRequest? left, AnalyzeDiaryRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AnalyzeDiaryRequest? left, AnalyzeDiaryRequest? right) => !(left == right);
}

// One entry, in the shape the diary already puts on the wire.
//
// The note is deliberately absent. It is the diary's free-text half, it is the
// most private thing this app stores, and nothing analyses it — the patterns are
// built on the tags beside it. Not sending it is what makes that guarantee true
// rather than merely intended.
public sealed class AnalyzeDiaryEntry : IEquatable<AnalyzeDiaryEntry>
{
    [JsonPropertyName("entryDate")] public DateOnly EntryDate { get; init; }
    [JsonPropertyName("mood")] public int Mood { get; init; }
    [JsonPropertyName("craving")] public int Craving { get; init; }
    [JsonPropertyName("usedToday")] public bool UsedToday { get; init; }
    [JsonPropertyName("triggers")] public IReadOnlyList<string> Triggers { get; init; }
    [JsonPropertyName("whatHelped")] public IReadOnlyList<string> WhatHelped { get; init; }

    public AnalyzeDiaryEntry(
        DateOnly entryDate,
        int mood,
        int craving,
        bool usedToday,
        IReadOnlyList<string> triggers,
        IReadOnlyList<string> whatHelped)
    {
        EntryDate = entryDate;
        Mood = mood;
        Craving = craving;
        UsedToday = usedToday;
        Triggers = triggers;
        WhatHelped = whatHelped;
    }

    public bool Equals(AnalyzeDiaryEntry? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(EntryDate, other.EntryDate)
        && EqualityComparer<int>.Default.Equals(Mood, other.Mood)
        && EqualityComparer<int>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<bool>.Default.Equals(UsedToday, other.UsedToday)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(Triggers, other.Triggers)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(WhatHelped, other.WhatHelped);

    public override bool Equals(object? obj) => Equals(obj as AnalyzeDiaryEntry);

    public override int GetHashCode() => HashCode.Combine(EntryDate, Mood, Craving, UsedToday, Triggers, WhatHelped);

    public override string ToString() =>
        $"AnalyzeDiaryEntry {{ EntryDate = {EntryDate}, Mood = {Mood}, Craving = {Craving}, "
        + $"UsedToday = {UsedToday}, Triggers = {Triggers}, WhatHelped = {WhatHelped} }}";

    public static bool operator ==(AnalyzeDiaryEntry? left, AnalyzeDiaryEntry? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AnalyzeDiaryEntry? left, AnalyzeDiaryEntry? right) => !(left == right);
}

// What the AI service made of them.
public sealed class DiaryAnalysis : IEquatable<DiaryAnalysis>
{
    // "ok" or "not_enough_data" — see DiaryInsightStatuses. The distinction is
    // the AI service's to make, because the threshold is its number.
    [JsonPropertyName("status")] public string Status { get; init; }

    [JsonPropertyName("entryCount")] public int EntryCount { get; init; }

    // How many entries it needs before it will say anything. Stored and passed
    // through to the client so the screen can say how much is left without this
    // backend keeping a second copy of a threshold it does not own.
    [JsonPropertyName("minimumEntries")] public int MinimumEntries { get; init; }

    [JsonPropertyName("insights")] public IReadOnlyList<AnalyzedInsight> Insights { get; init; }

    public DiaryAnalysis(string status, int entryCount, int minimumEntries, IReadOnlyList<AnalyzedInsight> insights)
    {
        Status = status;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        Insights = insights;
    }

    public bool Equals(DiaryAnalysis? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<IReadOnlyList<AnalyzedInsight>>.Default.Equals(Insights, other.Insights);

    public override bool Equals(object? obj) => Equals(obj as DiaryAnalysis);

    public override int GetHashCode() => HashCode.Combine(Status, EntryCount, MinimumEntries, Insights);

    public override string ToString() =>
        $"DiaryAnalysis {{ Status = {Status}, EntryCount = {EntryCount}, MinimumEntries = {MinimumEntries}, Insights = {Insights} }}";

    public static bool operator ==(DiaryAnalysis? left, DiaryAnalysis? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryAnalysis? left, DiaryAnalysis? right) => !(left == right);
}

public sealed class AnalyzedInsight : IEquatable<AnalyzedInsight>
{
    [JsonPropertyName("kind")] public string Kind { get; init; }
    [JsonPropertyName("statement")] public string Statement { get; init; }
    [JsonPropertyName("strategy")] public string Strategy { get; init; }

    // How far past its threshold the pattern landed. Not stored: the insights
    // arrive already ordered, and a number whose units differ per detector is
    // not something this backend should start ranking on. It is logged, so a
    // statement that surprised someone can be explained afterwards.
    [JsonPropertyName("strength")] public double Strength { get; init; }

    public AnalyzedInsight(string kind, string statement, string strategy, double strength)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
        Strength = strength;
    }

    public bool Equals(AnalyzedInsight? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy)
        && EqualityComparer<double>.Default.Equals(Strength, other.Strength);

    public override bool Equals(object? obj) => Equals(obj as AnalyzedInsight);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy, Strength);

    public override string ToString() =>
        $"AnalyzedInsight {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy}, Strength = {Strength} }}";

    public static bool operator ==(AnalyzedInsight? left, AnalyzedInsight? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AnalyzedInsight? left, AnalyzedInsight? right) => !(left == right);
}
