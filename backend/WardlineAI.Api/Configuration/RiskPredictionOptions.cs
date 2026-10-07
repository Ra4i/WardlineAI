using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class RiskPredictionOptions
{
    public const string SectionName = "RiskPrediction";

    public bool Enabled { get; set; } = true;

    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 6;

    [Range(7, 365)]
    public int WindowDays { get; set; } = 28;

    [Range(1, 1000)]
    public int MaxDiaryEntries { get; set; } = 300;

    [Range(1, 1000)]
    public int MaxChatSignals { get; set; } = 500;

    [Range(1, 1000)]
    public int MaxTaskSignals { get; set; } = 500;

    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 12;

    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 500;
}
