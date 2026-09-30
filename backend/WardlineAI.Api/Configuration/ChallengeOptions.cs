using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class ChallengeOptions
{
    public const string SectionName = "Challenges";

    public bool Enabled { get; set; } = true;

    [Range(0, 23)]
    public int RunAtUtcHour { get; set; } = 2;
}
