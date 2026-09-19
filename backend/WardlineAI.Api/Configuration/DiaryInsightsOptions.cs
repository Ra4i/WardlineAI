using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How often diary insights are recomputed, and over how much diary.
//
// Everything here is about scheduling and volume — when the sweep runs, how much
// history one computation reads, how often one person's reading may be retaken.
// What counts as a pattern is DiaryInsightsAnalyzer's decision and is tuned in
// its own named constants there; nothing in this file influences it. That is
// the same split AdaptationOptions keeps against TaskAdaptationLogic, for the
// same reason: a clinician reviewing why someone was told something about
// themselves should have one file to read, and it is not this one.
public class DiaryInsightsOptions
{
    public const string SectionName = "DiaryInsights";

    // Whether insights are recomputed in the background at all — both the queue
    // worker that runs after a diary save and the nightly sweep.
    //
    // One switch rather than two, because the two are the same feature seen from
    // different ends and there is no deployment that sensibly wants one without
    // the other. Off, nothing recomputes on its own and analysis happens only
    // when something asks for it directly, which is what lets the tests drive
    // the exact code path the schedule takes without a background thread racing
    // their assertions. Same arrangement as AdaptationOptions.Enabled.
    public bool Enabled { get; set; } = true;

    // The hour, UTC, the nightly sweep starts.
    //
    // An hour after task adaptation, so the two background sweeps do not compete
    // for the AI service, and in the small hours for the same reason adaptation
    // is: a reading should be waiting when someone opens the app, not appear
    // under their finger while they are reading the screen.
    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 4;

    // How much diary goes over. Four weeks — the upper end of the trailing
    // window the analysis is designed around.
    //
    // Long enough to hold three or four of each weekday, which is what a claim
    // about Fridays rests on, and short enough that a reading describes the
    // person someone is now rather than the one they were in the spring.
    [Range(7, 365)]
    public int WindowDays { get; set; } = 28;

    // A ceiling on entries per computation, since multiple entries a day are
    // allowed and a bad week can produce a lot of them. DiaryInsightsAnalyzer
    // truncates to its own, smaller maximum as well; this is about the size
    // of the query this backend runs.
    [Range(1, 1000)]
    public int MaxEntries { get; set; } = 300;

    // The least time between two analyses of one person's diary.
    //
    // Six hours rather than adaptation's twenty: a reading that is out of date
    // is worse here than there, because it is a sentence about someone rather
    // than a task on a list. Short enough that a day of writing is reflected by
    // evening, long enough that a burst of entries does not become a burst of
    // requests.
    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 6;

    // How many new entries since the last reading make one worth retaking
    // regardless of the interval above.
    //
    // This is the "after every N new diary entries" trigger. Three, because
    // three days of writing can genuinely change what the last three weeks say,
    // and because a person who has just filled in a gap should not have to wait
    // for the small hours to see it reflected.
    [Range(1, 100)]
    public int EntriesPerRefresh { get; set; } = 3;

    // The most people one sweep will analyse, so a night that falls behind fails
    // visibly in the logs rather than by running until morning.
    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 500;

    // How many refresh requests may be waiting at once.
    //
    // The queue is what keeps analysis off the diary-save path. It is bounded
    // and drops the newest request when full rather than making a save wait: a
    // person whose entry is stored but whose insights are a few hours stale has
    // lost nothing they can see, whereas a save that blocks on a queue is the
    // one failure this feature is forbidden to cause. The nightly sweep picks up
    // anything dropped.
    [Range(1, 100000)]
    public int QueueCapacity { get; set; } = 1000;
}
