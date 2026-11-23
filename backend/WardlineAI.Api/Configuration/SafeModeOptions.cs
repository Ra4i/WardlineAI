using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class SafeModeOptions
{
    public const string SectionName = "SafeMode";

    public bool Enabled { get; set; } = true;

    [Range(1, 60)]
    public int PollIntervalMinutes { get; set; } = 1;

    [Range(1, 1440)]
    public int DefaultInactivityThresholdMinutes { get; set; } = 60;

    // 15 minutes is three client location pings (one every 5 minutes), so a
    // single missed or delayed ping cannot raise an alert by itself.
    [Range(1, 1440)]
    public int MinInactivityThresholdMinutes { get; set; } = 15;

    [Range(1, 10080)]
    public int MaxInactivityThresholdMinutes { get; set; } = 1440;

    // A threshold stored before the minimum was raised is read as the minimum,
    // so no row alerts sooner than the current rule allows.
    public int EffectiveThreshold(int storedMinutes) => Math.Max(storedMinutes, MinInactivityThresholdMinutes);
}
