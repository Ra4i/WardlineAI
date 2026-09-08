using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How often the inactivity sweep polls, and the bounds a user's own threshold
// must fall within. Unlike AdaptationOptions' nightly RunAtUtcHour, this job
// runs continuously on a short interval — an inactivity breach is time
// sensitive in a way a plan adaptation is not, and a threshold measured in
// minutes cannot be checked once a day and still mean anything.
public class SafeModeOptions
{
    public const string SectionName = "SafeMode";

    // Whether the sweep runs at all. Off leaves the manual endpoints working,
    // the same reasoning AdaptationOptions.Enabled uses.
    public bool Enabled { get; set; } = true;

    [Range(1, 60)]
    public int PollIntervalMinutes { get; set; } = 1;

    [Range(1, 1440)]
    public int DefaultInactivityThresholdMinutes { get; set; } = 60;

    [Range(1, 1440)]
    public int MinInactivityThresholdMinutes { get; set; } = 5;

    [Range(1, 10080)]
    public int MaxInactivityThresholdMinutes { get; set; } = 1440;
}
