using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class SosNotificationOptions
{
    public const string SectionName = "SosNotification";

    public bool Enabled { get; set; } = true;

    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    [Range(0, 300)]
    public int InitialBackoffSeconds { get; set; } = 2;

    [Range(1, 10)]
    public int BackoffMultiplier { get; set; } = 2;

    [Range(1, 100000)]
    public int QueueCapacity { get; set; } = 500;
}
