namespace WardlineAI.Maui.Services.Progress;

// Mirrors the API's progress contracts — see the backend's ProgressResponse.
//
// Every metric is nullable, and deliberately so: a day the nightly rollup had
// no signal for is a day these are null, never a fabricated zero. A day with
// no row at all is not represented here either — GET /progress only sends
// back the days it actually rolled up, so a gap in the list IS the gap.
public sealed class ProgressSnapshot : IEquatable<ProgressSnapshot>
{
    public DateOnly Date { get; init; }
    public int? Mood { get; init; }
    public int? Craving { get; init; }
    public bool? UsedToday { get; init; }
    public int? TasksCompleted { get; init; }
    public int? TasksTotal { get; init; }
    public double? SleepHours { get; init; }
    public int? ActivityMinutes { get; init; }

    public ProgressSnapshot(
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

    public bool Equals(ProgressSnapshot? other) =>
        other is not null
        && EqualityComparer<DateOnly>.Default.Equals(Date, other.Date)
        && EqualityComparer<int?>.Default.Equals(Mood, other.Mood)
        && EqualityComparer<int?>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<bool?>.Default.Equals(UsedToday, other.UsedToday)
        && EqualityComparer<int?>.Default.Equals(TasksCompleted, other.TasksCompleted)
        && EqualityComparer<int?>.Default.Equals(TasksTotal, other.TasksTotal)
        && EqualityComparer<double?>.Default.Equals(SleepHours, other.SleepHours)
        && EqualityComparer<int?>.Default.Equals(ActivityMinutes, other.ActivityMinutes);

    public override bool Equals(object? obj) => Equals(obj as ProgressSnapshot);

    public override int GetHashCode() => HashCode.Combine(Date, Mood, Craving, UsedToday, TasksCompleted, TasksTotal, SleepHours, ActivityMinutes);

    public override string ToString() =>
        $"ProgressSnapshot {{ Date = {Date}, Mood = {Mood}, Craving = {Craving}, UsedToday = {UsedToday}, TasksCompleted = {TasksCompleted}, TasksTotal = {TasksTotal}, SleepHours = {SleepHours}, ActivityMinutes = {ActivityMinutes} }}";

    public static bool operator ==(ProgressSnapshot? left, ProgressSnapshot? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProgressSnapshot? left, ProgressSnapshot? right) => !(left == right);
}

public sealed class ProgressResponse : IEquatable<ProgressResponse>
{
    public string Range { get; init; }
    public IReadOnlyList<ProgressSnapshot> Snapshots { get; init; }

    public ProgressResponse(string range, IReadOnlyList<ProgressSnapshot> snapshots)
    {
        Range = range;
        Snapshots = snapshots;
    }

    public bool Equals(ProgressResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Range, other.Range)
        && EqualityComparer<IReadOnlyList<ProgressSnapshot>>.Default.Equals(Snapshots, other.Snapshots);

    public override bool Equals(object? obj) => Equals(obj as ProgressResponse);

    public override int GetHashCode() => HashCode.Combine(Range, Snapshots);

    public override string ToString() => $"ProgressResponse {{ Range = {Range}, Snapshots = {Snapshots} }}";

    public static bool operator ==(ProgressResponse? left, ProgressResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ProgressResponse? left, ProgressResponse? right) => !(left == right);
}
