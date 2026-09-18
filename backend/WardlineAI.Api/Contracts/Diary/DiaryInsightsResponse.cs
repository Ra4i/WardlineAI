namespace WardlineAI.Api.Contracts.Diary;

// What GET /diary-insights returns.
//
// Always a 200, never a 404. A person with no insights yet has not asked for
// something that does not exist — they have a diary that is too short to say
// anything about, which is an ordinary state on the way to a longer one. A 404
// would make the client treat the commonest case as an error.
public sealed class DiaryInsightsResponse : IEquatable<DiaryInsightsResponse>
{
    // "ok" or "not_enough_data" — see DiaryInsightStatuses. The client shows
    // something different for each, and the difference matters: "we have not
    // found a pattern" and "keep writing, there is not enough yet" are opposite
    // messages to someone three days into a diary.
    public string Status { get; init; }

    // The statements themselves, newest reading, strongest first. Legitimately
    // empty on an "ok" status: a diary with no pattern in it is the ordinary
    // case, and filling the space with an invented one is the one thing this
    // feature must never do.
    public IReadOnlyList<DiaryInsightResponse> Insights { get; init; }

    // How many entries the reading was taken over, and how many are needed
    // before anything is claimed. Both come from the AI service, so the screen
    // can say "three more days" without holding its own copy of a threshold
    // neither it nor this backend decides.
    public int EntryCount { get; init; }
    public int MinimumEntries { get; init; }

    // When the reading was taken, or null if none ever has been.
    //
    // Sent because an insight is only as good as the window behind it: a
    // statement about someone's last three weeks, shown a month later, is about
    // weeks that have passed. The screen can say when it last looked.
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
