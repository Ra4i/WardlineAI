namespace WardlineAI.Maui.Services.Progress;

public static class ProgressCalculations
{
    public static int StreakDays(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        if (snapshots.Count == 0)
        {
            return 0;
        }

        var byDate = snapshots.ToDictionary(snapshot => snapshot.Date);
        var cursor = snapshots.Max(snapshot => snapshot.Date);
        var streak = 0;

        while (byDate.TryGetValue(cursor, out var day) && day.UsedToday == false)
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    public static IReadOnlyList<IReadOnlyList<(DateOnly Date, int Mood)>> MoodSegments(
        IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var points = snapshots
            .Where(snapshot => snapshot.Mood is not null)
            .Select(snapshot => (snapshot.Date, Mood: snapshot.Mood!.Value))
            .OrderBy(point => point.Date)
            .ToList();

        var segments = new List<List<(DateOnly Date, int Mood)>>();

        foreach (var point in points)
        {
            var current = segments.Count > 0 ? segments[^1] : null;

            if (current is not null && current[^1].Date.AddDays(1) == point.Date)
            {
                current.Add(point);
            }
            else
            {
                segments.Add([point]);
            }
        }

        return segments;
    }

    public static IReadOnlyList<(DateOnly Date, double Rate)> CompletionRatePoints(
        IReadOnlyList<ProgressSnapshot> snapshots) =>
        [
            .. snapshots
                .Where(snapshot => snapshot.TasksTotal is > 0)
                .OrderBy(snapshot => snapshot.Date)
                .Select(snapshot => (snapshot.Date, Rate: (double)snapshot.TasksCompleted!.Value / snapshot.TasksTotal!.Value)),
        ];

    public static bool HasSleepActivityData(IReadOnlyList<ProgressSnapshot> snapshots) =>
        snapshots.Any(snapshot => snapshot.SleepHours is not null || snapshot.ActivityMinutes is not null);

    public static IReadOnlyList<(DateOnly Date, double Hours)> SleepPoints(
        IReadOnlyList<ProgressSnapshot> snapshots) =>
        [
            .. snapshots
                .Where(snapshot => snapshot.SleepHours is not null)
                .OrderBy(snapshot => snapshot.Date)
                .Select(snapshot => (snapshot.Date, Hours: snapshot.SleepHours!.Value)),
        ];

    public static IReadOnlyList<(DateOnly Date, double Minutes)> ActivityPoints(
        IReadOnlyList<ProgressSnapshot> snapshots) =>
        [
            .. snapshots
                .Where(snapshot => snapshot.ActivityMinutes is not null)
                .OrderBy(snapshot => snapshot.Date)
                .Select(snapshot => (snapshot.Date, Minutes: (double)snapshot.ActivityMinutes!.Value)),
        ];
}
