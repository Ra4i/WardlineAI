using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class AdaptationOptions
{
    public const string SectionName = "Adaptation";

    public bool Enabled { get; set; } = true;

    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 3;

    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 20;

    [Range(1, 90)]
    public int MaxHorizonDays { get; set; } = 7;

    [Range(1, 500)]
    public int HistoryWindow { get; set; } = 30;

    [Range(1, 100000)]
    public int MaxPlansPerRun { get; set; } = 500;
}
