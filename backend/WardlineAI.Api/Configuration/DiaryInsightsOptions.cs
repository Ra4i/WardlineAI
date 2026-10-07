using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class DiaryInsightsOptions
{
    public const string SectionName = "DiaryInsights";

    public bool Enabled { get; set; } = true;

    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 4;

    [Range(7, 365)]
    public int WindowDays { get; set; } = 28;

    [Range(1, 1000)]
    public int MaxEntries { get; set; } = 300;

    [Range(1, 168)]
    public int MinimumHoursBetweenRuns { get; set; } = 6;

    [Range(1, 100)]
    public int EntriesPerRefresh { get; set; } = 3;

    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 500;

    [Range(1, 100000)]
    public int QueueCapacity { get; set; } = 1000;
}
