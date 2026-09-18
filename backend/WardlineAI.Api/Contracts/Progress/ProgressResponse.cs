namespace WardlineAI.Api.Contracts.Progress;

// What GET /progress returns: the caller's own snapshots inside the requested
// window, oldest first.
//
// Sparse, deliberately. A day with no snapshot row is not sent as a row full of
// nulls — it is simply absent, which is what ProgressRollupService's own
// "nothing to roll up" decision already means: the app had no signal for that
// user on that day at all. The chart is expected to read a missing date as a
// gap rather than as a flat zero; padding every day in would make every gap
// look like a network response the client forgot to fill in, when it is
// instead the truest thing this endpoint can say about that day.
public sealed class ProgressResponse : IEquatable<ProgressResponse>
{
    // "7d", "30d" or "90d" — echoed back rather than re-derived, so the client
    // can label the chart from the same value it asked for.
    public string Range { get; init; }

    public IReadOnlyList<ProgressSnapshotResponse> Snapshots { get; init; }

    public ProgressResponse(string range, IReadOnlyList<ProgressSnapshotResponse> snapshots)
    {
        Range = range;
        Snapshots = snapshots;
    }

    public bool Equals(ProgressResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Range, other.Range)
        && EqualityComparer<IReadOnlyList<ProgressSnapshotResponse>>.Default.Equals(Snapshots, other.Snapshots);

    public override bool Equals(object? obj) => Equals(obj as ProgressResponse);

    public override int GetHashCode() => HashCode.Combine(Range, Snapshots);

    public override string ToString() => $"ProgressResponse {{ Range = {Range}, Snapshots = {Snapshots} }}";

    public static bool operator ==(ProgressResponse? left, ProgressResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProgressResponse? left, ProgressResponse? right) => !(left == right);
}

public sealed class ProgressSnapshotResponse : IEquatable<ProgressSnapshotResponse>
{
    public DateOnly Date { get; init; }

    // Each nullable on its own: a day rolled up from a diary entry but no due
    // task has real mood/craving/usedToday values and null task figures, or the
    // other way round. See ProgressSnapshot for what makes each one null.
    public int? Mood { get; init; }
    public int? Craving { get; init; }
    public bool? UsedToday { get; init; }
    public int? TasksCompleted { get; init; }
    public int? TasksTotal { get; init; }
    public double? SleepHours { get; init; }
    public int? ActivityMinutes { get; init; }

    public ProgressSnapshotResponse(
        DateOnly date,
        int? mood,
        int? craving,
        bool? usedToday,
        int? tasksCompleted,
        int? tasksTotal,
        double? sleepHours,
        int? activityMinutes)
    {
        Date = date;
        Mood = mood;
        Craving = craving;
        UsedToday = usedToday;
        TasksCompleted = tasksCompleted;
        TasksTotal = tasksTotal;
        SleepHours = sleepHours;
        ActivityMinutes = activityMinutes;
    }

    public bool Equals(ProgressSnapshotResponse? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(Date, other.Date)
        && EqualityComparer<int?>.Default.Equals(Mood, other.Mood)
        && EqualityComparer<int?>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<bool?>.Default.Equals(UsedToday, other.UsedToday)
        && EqualityComparer<int?>.Default.Equals(TasksCompleted, other.TasksCompleted)
        && EqualityComparer<int?>.Default.Equals(TasksTotal, other.TasksTotal)
        && EqualityComparer<double?>.Default.Equals(SleepHours, other.SleepHours)
        && EqualityComparer<int?>.Default.Equals(ActivityMinutes, other.ActivityMinutes);

    public override bool Equals(object? obj) => Equals(obj as ProgressSnapshotResponse);

    public override int GetHashCode() =>
        HashCode.Combine(Date, Mood, Craving, UsedToday, TasksCompleted, TasksTotal, SleepHours, ActivityMinutes);

    public override string ToString() =>
        $"ProgressSnapshotResponse {{ Date = {Date}, Mood = {Mood}, Craving = {Craving}, UsedToday = {UsedToday}, "
        + $"TasksCompleted = {TasksCompleted}, TasksTotal = {TasksTotal}, SleepHours = {SleepHours}, "
        + $"ActivityMinutes = {ActivityMinutes} }}";

    public static bool operator ==(ProgressSnapshotResponse? left, ProgressSnapshotResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProgressSnapshotResponse? left, ProgressSnapshotResponse? right) => !(left == right);
}
