namespace WardlineAI.Maui.Tests;

// TASK-017's client-side transforms, tested the way the spec asks for: no
// device, just arithmetic against raw snapshots the way GET /progress would
// actually hand them over — sparse, with gaps a real day of no diary or no
// due task would leave.
public class ProgressCalculationsTests
{
    // ---- StreakDays -----------------------------------------------------------

    [Fact]
    public void No_snapshots_is_a_streak_of_zero()
    {
        Assert.Equal(0, ProgressCalculations.StreakDays([]));
    }

    [Fact]
    public void Consecutive_substance_free_days_count_the_whole_run()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, usedToday: false),
            Snapshot(today.AddDays(-1), usedToday: false),
            Snapshot(today.AddDays(-2), usedToday: false),
        };

        Assert.Equal(3, ProgressCalculations.StreakDays(snapshots));
    }

    [Fact]
    public void A_day_that_used_stops_the_count_there()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, usedToday: false),
            Snapshot(today.AddDays(-1), usedToday: false),
            Snapshot(today.AddDays(-2), usedToday: true),
            Snapshot(today.AddDays(-3), usedToday: false),
        };

        // The run before the use does not count toward a streak that broke.
        Assert.Equal(2, ProgressCalculations.StreakDays(snapshots));
    }

    // The rollup writes yesterday's row tonight, so there is never a snapshot
    // for today — the streak has to be answerable anyway, anchored on the
    // newest day this app actually has a reading for.
    [Fact]
    public void The_streak_is_anchored_on_the_newest_snapshot_not_on_today()
    {
        var yesterday = Today().AddDays(-1);

        var snapshots = new[]
        {
            Snapshot(yesterday, usedToday: false),
            Snapshot(yesterday.AddDays(-1), usedToday: false),
        };

        Assert.Equal(2, ProgressCalculations.StreakDays(snapshots));
    }

    // A day with no row at all is not evidence of a substance-free day, and
    // must stop the count exactly like a day that reports actual use.
    [Fact]
    public void A_missing_day_stops_the_count_like_a_used_day_would()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, usedToday: false),

            // today - 1 is missing entirely.
            Snapshot(today.AddDays(-2), usedToday: false),
        };

        Assert.Equal(1, ProgressCalculations.StreakDays(snapshots));
    }

    // A row can exist for a day with a task due but no diary entry — usedToday
    // is null then, not false, and must not be read as a clean day.
    [Fact]
    public void A_day_with_no_diary_signal_stops_the_count()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, usedToday: false),
            Snapshot(today.AddDays(-1), usedToday: null),
            Snapshot(today.AddDays(-2), usedToday: false),
        };

        Assert.Equal(1, ProgressCalculations.StreakDays(snapshots));
    }

    // ---- MoodSegments -----------------------------------------------------------

    [Fact]
    public void No_mood_data_is_no_segments()
    {
        Assert.Empty(ProgressCalculations.MoodSegments([Snapshot(Today(), mood: null)]));
    }

    [Fact]
    public void Consecutive_days_form_one_segment()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today.AddDays(-2), mood: 3),
            Snapshot(today.AddDays(-1), mood: 4),
            Snapshot(today, mood: 2),
        };

        var segments = ProgressCalculations.MoodSegments(snapshots);

        var segment = Assert.Single(segments);
        Assert.Equal(3, segment.Count);
        Assert.Equal([3, 4, 2], segment.Select(point => point.Mood));
    }

    // A gap in the diary must read as a break on the chart, not a smoothed
    // line across days nobody described.
    [Fact]
    public void A_gap_in_the_dates_splits_the_run_into_two_segments()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today.AddDays(-5), mood: 3),

            // A four-day gap.
            Snapshot(today, mood: 4),
        };

        var segments = ProgressCalculations.MoodSegments(snapshots);

        Assert.Equal(2, segments.Count);
        Assert.Single(segments[0]);
        Assert.Single(segments[1]);
    }

    // A row that exists but has no mood — a day with a task due and no diary
    // entry — is a gap too, exactly like a missing row.
    [Fact]
    public void A_row_with_a_null_mood_breaks_the_run_like_a_missing_row()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today.AddDays(-2), mood: 3),
            Snapshot(today.AddDays(-1), mood: null),
            Snapshot(today, mood: 4),
        };

        var segments = ProgressCalculations.MoodSegments(snapshots);

        Assert.Equal(2, segments.Count);
    }

    [Fact]
    public void Segments_are_ordered_oldest_first_regardless_of_input_order()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, mood: 5),
            Snapshot(today.AddDays(-1), mood: 1),
        };

        var segment = Assert.Single(ProgressCalculations.MoodSegments(snapshots));

        Assert.Equal([1, 5], segment.Select(point => point.Mood));
    }

    // ---- CompletionRatePoints ---------------------------------------------------

    [Fact]
    public void A_day_with_no_tasks_due_contributes_no_point()
    {
        var snapshots = new[] { Snapshot(Today(), tasksTotal: null, tasksCompleted: null) };

        Assert.Empty(ProgressCalculations.CompletionRatePoints(snapshots));
    }

    [Fact]
    public void The_rate_is_completed_over_total()
    {
        var snapshots = new[] { Snapshot(Today(), tasksTotal: 4, tasksCompleted: 3) };

        var point = Assert.Single(ProgressCalculations.CompletionRatePoints(snapshots));

        Assert.Equal(0.75, point.Rate);
    }

    [Fact]
    public void Completion_points_are_ordered_oldest_first()
    {
        var today = Today();

        var snapshots = new[]
        {
            Snapshot(today, tasksTotal: 1, tasksCompleted: 1),
            Snapshot(today.AddDays(-1), tasksTotal: 2, tasksCompleted: 0),
        };

        var points = ProgressCalculations.CompletionRatePoints(snapshots);

        Assert.Equal([today.AddDays(-1), today], points.Select(point => point.Date));
    }

    // ---- Sleep / activity --------------------------------------------------------

    [Fact]
    public void No_sleep_or_activity_reading_reports_no_data()
    {
        var snapshots = new[] { Snapshot(Today(), sleepHours: null, activityMinutes: null) };

        Assert.False(ProgressCalculations.HasSleepActivityData(snapshots));
    }

    [Theory]
    [InlineData(7.5, null)]
    [InlineData(null, 30)]
    public void Either_reading_alone_is_enough_to_report_data(double? sleep, int? activity)
    {
        var snapshots = new[] { Snapshot(Today(), sleepHours: sleep, activityMinutes: activity) };

        Assert.True(ProgressCalculations.HasSleepActivityData(snapshots));
    }

    [Fact]
    public void Sleep_points_skip_days_with_no_reading()
    {
        var snapshots = new[]
        {
            Snapshot(Today(), sleepHours: 6.5),
            Snapshot(Today().AddDays(-1), sleepHours: null),
        };

        var point = Assert.Single(ProgressCalculations.SleepPoints(snapshots));

        Assert.Equal(6.5, point.Hours);
    }

    // ---- Helpers ------------------------------------------------------------------

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static ProgressSnapshot Snapshot(
        DateOnly date,
        int? mood = null,
        int? craving = null,
        bool? usedToday = null,
        int? tasksCompleted = null,
        int? tasksTotal = null,
        double? sleepHours = null,
        int? activityMinutes = null) =>
        new(date, mood, craving, usedToday, tasksCompleted, tasksTotal, sleepHours, activityMinutes);
}
