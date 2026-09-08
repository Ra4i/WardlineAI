using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// When the nightly challenge assignment runs.
//
// Same split as ProgressOptions and AdaptationOptions: this file is about
// scheduling. Which challenges a day gets is ChallengeSelection's decision,
// not this one — and the read path assigns on demand regardless of whether
// this job ran, so Enabled=false never produces an empty challenges card.
public class ChallengeOptions
{
    public const string SectionName = "Challenges";

    public bool Enabled { get; set; } = true;

    // The hour, UTC, the nightly sweep starts. Ahead of the other nightly
    // jobs, so a fresh day's set is already in place before anything else
    // that morning has run.
    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 2;
}
