namespace WardlineAI.Maui.Services.Progress;

// Every client-side transform the Progress screen draws from raw snapshots.
//
// Free of Microsoft.Maui types, like DashboardPresenter and DiaryInsightsPanel,
// so the test project links it in and asserts the arithmetic without a device
// — which matters here more than most of this app's logic, since a streak
// count or a completion rate that is wrong is wrong in a way nothing on the
// screen would otherwise catch.
public static class ProgressCalculations
{
    // The current substance-free streak: consecutive days, walking backward
    // from the most recent one this app actually has a reading for, where
    // usedToday is explicitly false.
    //
    // Anchored on the newest snapshot rather than on today, deliberately. The
    // nightly rollup writes yesterday's row tonight, so there is never a
    // snapshot for today until tomorrow — anchoring on today would report
    // everyone's streak as broken every single day before that job runs.
    // Anchoring on the newest row instead answers the question someone is
    // actually asking: "as of the last day this app knows about, how long has
    // it been?"
    //
    // A day with no row at all, or a row whose usedToday is null, stops the
    // count exactly like a day that reports actual use — a gap is not
    // evidence of a substance-free day, and treating it as one would be
    // fabricating the best possible answer for the one metric where that
    // matters most.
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

    // The mood trend, split into runs of calendar-consecutive days.
    //
    // A day with no entry — no row, or a row with a null mood — is a gap the
    // chart must show as one: joining the point before it to the point after
    // would draw a trend across days nobody described. Each inner list is one
    // unbroken run; the chart draws a line within a run and a break between
    // runs.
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

    // One point per day that had tasks due, out of what was due that day. A
    // day with no tasks due (a null total) contributes no point at all rather
    // than a bar reading zero, which would misread as "nothing got done"
    // rather than the true fact, "nothing was asked".
    public static IReadOnlyList<(DateOnly Date, double Rate)> CompletionRatePoints(
        IReadOnlyList<ProgressSnapshot> snapshots) =>
        [
            .. snapshots
                .Where(snapshot => snapshot.TasksTotal is > 0)
                .OrderBy(snapshot => snapshot.Date)
                .Select(snapshot => (snapshot.Date, Rate: (double)snapshot.TasksCompleted!.Value / snapshot.TasksTotal!.Value)),
        ];

    // Whether any snapshot in the range carries a manual sleep or activity
    // reading. Both are unpopulated until a manual-entry feature or a
    // wearable integration exists to fill them — see the backend's
    // ProgressSnapshot — so this is expected to be false for every account
    // today, and the section stays hidden entirely rather than rendered
    // empty.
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
