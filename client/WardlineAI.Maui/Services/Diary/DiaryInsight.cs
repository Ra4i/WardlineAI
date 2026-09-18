namespace WardlineAI.Maui.Services.Diary;

// Mirrors the API's diary-insights contracts.

public sealed class DiaryInsights : IEquatable<DiaryInsights>
{
    public string Status { get; init; }
    public IReadOnlyList<DiaryInsight> Insights { get; init; }
    public int EntryCount { get; init; }

    // How many entries are needed before anything is claimed. Zero when nobody
    // has been asked yet — the AI service owns this number and the app does not
    // keep a copy, so "три записа още" is only said when the API has said it.
    public int MinimumEntries { get; init; }

    public DateTimeOffset? GeneratedAt { get; init; }

    public DiaryInsights(string status, IReadOnlyList<DiaryInsight> insights, int entryCount, int minimumEntries, DateTimeOffset? generatedAt)
    {
        Status = status;
        Insights = insights;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        GeneratedAt = generatedAt;
    }

    public bool Equals(DiaryInsights? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<IReadOnlyList<DiaryInsight>>.Default.Equals(Insights, other.Insights)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as DiaryInsights);

    public override int GetHashCode() => HashCode.Combine(Status, Insights, EntryCount, MinimumEntries, GeneratedAt);

    public override string ToString() =>
        $"DiaryInsights {{ Status = {Status}, Insights = {Insights}, EntryCount = {EntryCount}, MinimumEntries = {MinimumEntries}, GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(DiaryInsights? left, DiaryInsights? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryInsights? left, DiaryInsights? right) => !(left == right);
}

public sealed class DiaryInsight : IEquatable<DiaryInsight>
{
    public string Kind { get; init; }
    public string Statement { get; init; }
    public string Strategy { get; init; }

    public DiaryInsight(string kind, string statement, string strategy)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
    }

    public bool Equals(DiaryInsight? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy);

    public override bool Equals(object? obj) => Equals(obj as DiaryInsight);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy);

    public override string ToString() => $"DiaryInsight {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy} }}";

    public static bool operator ==(DiaryInsight? left, DiaryInsight? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryInsight? left, DiaryInsight? right) => !(left == right);
}

// Whether there was enough diary to say anything at all.
//
// The distinction is the whole reason this screen can be honest. "We looked and
// found no pattern" and "there is not enough diary yet" are opposite messages to
// someone three days in, and the app says a different thing for each.
public static class DiaryInsightStatuses
{
    public const string Ok = "ok";
    public const string NotEnoughData = "not_enough_data";
}
