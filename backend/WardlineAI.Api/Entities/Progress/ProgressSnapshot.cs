namespace WardlineAI.Api.Entities.Progress;

public class ProgressSnapshot
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly SnapshotDate { get; set; }

    public int? Mood { get; set; }
    public int? Craving { get; set; }
    public bool? UsedToday { get; set; }

    public int? TasksCompleted { get; set; }
    public int? TasksTotal { get; set; }

    public double? SleepHours { get; set; }
    public int? ActivityMinutes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
