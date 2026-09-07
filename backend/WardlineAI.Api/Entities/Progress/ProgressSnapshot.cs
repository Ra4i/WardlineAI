namespace WardlineAI.Api.Entities.Progress;

// One user's one day, rolled up from that day's diary and task completions.
//
// Typed columns rather than the initial schema's generic metrics jsonb: TASK-016
// knows exactly what a day can say, and a row the client can chart without first
// learning a schema is worth more than one that could hold anything. Every
// column here is nullable on purpose — see the note on UsedToday below, which is
// the general rule for the whole row: a signal that was never taken is null,
// never a fabricated zero.
public class ProgressSnapshot
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly SnapshotDate { get; set; }

    // The day's diary, aggregated. Multiple entries a day are allowed — see
    // JournalEntry — so a day with any entries has an opinion on all three:
    //
    //   Mood and Craving are the average across the day's entries, rounded to
    //   the nearest whole number on their own scale. A day is not one moment,
    //   and an average is a fairer summary of it than whichever entry happened
    //   to be written last.
    //
    //   UsedToday is true if ANY entry that day reported using. A streak is
    //   broken by the use happening at all, not by how the rest of the day
    //   went — someone who used once and then wrote about feeling better twice
    //   still used today.
    //
    // Null, all three, on a day with no diary entry at all. Never zero: a mood
    // of 0 is not on DiaryScales, and reporting it would read as a real
    // measurement of a day nobody described.
    public int? Mood { get; set; }
    public int? Craving { get; set; }
    public bool? UsedToday { get; set; }

    // Task completion for the day, out of what was due that day across every
    // plan the user has had — not just the plan currently active, since a
    // superseded plan's tasks were still real homework on the day they were
    // due.
    //
    // Both null together when nothing was due: a completion rate needs a
    // denominator, and 0 of 0 reads as data about a day that in fact asked
    // nothing of anyone.
    public int? TasksCompleted { get; set; }
    public int? TasksTotal { get; set; }

    // Manual-entry fields, never written by the nightly rollup. Left null
    // until either a manual-entry endpoint or a wearable integration exists to
    // fill them — see TASK-016's spec. A day with nothing here is a day this
    // app has no signal for, not a day with no sleep or no activity.
    public double? SleepHours { get; set; }
    public int? ActivityMinutes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
