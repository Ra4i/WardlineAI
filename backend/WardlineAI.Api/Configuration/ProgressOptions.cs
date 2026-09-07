using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// When the nightly progress rollup runs, and how much of it one sweep will do.
//
// Same split as AdaptationOptions and DiaryInsightsOptions: this file is about
// scheduling and volume. What a day's rollup actually aggregates — a day's
// diary, a day's task completions — is ProgressRollupService's decision, not
// this one.
public class ProgressOptions
{
    public const string SectionName = "Progress";

    // Whether the nightly rollup runs at all. Same arrangement as the other two
    // nightly jobs: off leaves nothing charting itself in the background, which
    // is what lets a test drive RunOnceAsync directly without a timer racing it.
    public bool Enabled { get; set; } = true;

    // The hour, UTC, the nightly sweep starts. After task adaptation and diary
    // insights, so the three nightly jobs do not compete, and still in the
    // small hours: a chart should be waiting when the Progress screen opens,
    // not visibly catching up while someone is looking at it.
    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 5;

    // The most users one sweep will roll up, so a night that falls behind fails
    // visibly in the logs rather than by running until morning.
    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 1000;
}
