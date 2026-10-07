namespace WardlineAI.Api.Contracts.Diary;

public sealed class DiaryInsightsResponse : IEquatable<DiaryInsightsResponse>
{
    public string Status { get; init; }

    public IReadOnlyList<DiaryInsightResponse> Insights { get; init; }

    public int EntryCount { get; init; }
    public int MinimumEntries { get; init; }

    public DateTimeOffset? GeneratedAt { get; init; }

    public DiaryInsightsResponse(
        string status,
        IReadOnlyList<DiaryInsightResponse> insights,
        int entryCount,
        int minimumEntries,
        DateTimeOffset? generatedAt)
    {
        Status = status;
        Insights = insights;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        GeneratedAt = generatedAt;
    }

    public bool Equals(DiaryInsightsResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<IReadOnlyList<DiaryInsightResponse>>.Default.Equals(Insights, other.Insights)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as DiaryInsightsResponse);

    public override int GetHashCode() => HashCode.Combine(Status, Insights, EntryCount, MinimumEntries, GeneratedAt);

    public override string ToString() =>
        $"DiaryInsightsResponse {{ Status = {Status}, Insights = {Insights}, EntryCount = {EntryCount}, "
        + $"MinimumEntries = {MinimumEntries}, GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(DiaryInsightsResponse? left, DiaryInsightsResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryInsightsResponse? left, DiaryInsightsResponse? right) => !(left == right);
}

public sealed class DiaryInsightResponse : IEquatable<DiaryInsightResponse>
{
    public string Kind { get; init; }
    public string Statement { get; init; }
    public string Strategy { get; init; }

    public DiaryInsightResponse(string kind, string statement, string strategy)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
    }

    public bool Equals(DiaryInsightResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy);

    public override bool Equals(object? obj) => Equals(obj as DiaryInsightResponse);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy);

    public override string ToString() => $"DiaryInsightResponse {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy} }}";

    public static bool operator ==(DiaryInsightResponse? left, DiaryInsightResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryInsightResponse? left, DiaryInsightResponse? right) => !(left == right);
}
