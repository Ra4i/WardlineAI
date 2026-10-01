using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1_000_000)]
    public int DefaultPermitLimit { get; set; } = 120;

    [Range(1, 3600)]
    public int DefaultWindowSeconds { get; set; } = 60;

    [Range(1, 1_000_000)]
    public int SosPermitLimit { get; set; } = 20;

    [Range(1, 3600)]
    public int SosWindowSeconds { get; set; } = 300;

    [Range(1, 1_000_000)]
    public int ChatPermitLimit { get; set; } = 30;

    [Range(1, 3600)]
    public int ChatWindowSeconds { get; set; } = 60;

    [Range(0, 1000)]
    public int QueueLimit { get; set; } = 5;
}
