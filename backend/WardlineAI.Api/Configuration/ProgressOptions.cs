using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class ProgressOptions
{
    public const string SectionName = "Progress";

    public bool Enabled { get; set; } = true;

    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 5;

    [Range(1, 100000)]
    public int MaxUsersPerRun { get; set; } = 1000;
}
