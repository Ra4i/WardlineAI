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

    [Range(1, 1440)]
    public int MinInactivityThresholdMinutes { get; set; } = 5;

    [Range(1, 10080)]
    public int MaxInactivityThresholdMinutes { get; set; } = 1440;
}
