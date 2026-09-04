using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How and when plans are adapted.
//
// Everything here is about scheduling and volume — when the job runs, how often
// a plan may grow, how far ahead it is allowed to reach. What the next tasks
// actually are is the AI service's decision and is tuned in its own
// adaptation_config.py; nothing in this file influences that.
public class AdaptationOptions
{
    public const string SectionName = "Adaptation";

    // Whether the nightly job runs at all. Off leaves the on-demand trigger
    // working, so adaptation can be exercised in an environment where a
    // background timer would be a nuisance.
    public bool Enabled { get; set; } = true;

    // The hour, UTC, the nightly sweep starts. Small hours by design: the batch
    // should be waiting when someone opens the app in the morning, not appear
    // under their finger while they are reading the list.
    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 3;

    // The least time between two adaptations of one plan. Slightly under a day,
    // so a nightly run is never skipped for being a few minutes early, and far
    // enough over half a day that a restart cannot produce two batches in one
    // night.
    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 20;

    // How far ahead a plan may already be dated before adaptation leaves it
    // alone.
    //
    // This is what keeps the plan from outrunning its owner. A batch extends
    // the plan past its last dated task, so without a ceiling a nightly job
    // would add days faster than they pass and the list would become a month of
    // homework — the exact thing plan generation spreads tasks out to avoid.
    [Range(1, 90)]
    public int MaxHorizonDays { get; set; } = 7;

    // How many of the user's recent tasks are forwarded as history.
    //
    // Deliberately more than the AI service reads: it truncates to its own
    // window, and how much history is enough is its decision to tune, not this
    // backend's to second-guess.
    [Range(1, 500)]
    public int HistoryWindow { get; set; } = 30;

    // The most plans one sweep will touch, so a night that falls behind fails
    // visibly in the logs rather than by running until morning.
    [Range(1, 100000)]
    public int MaxPlansPerRun { get; set; } = 500;
}
