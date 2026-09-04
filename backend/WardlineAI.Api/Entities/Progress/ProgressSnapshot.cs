namespace WardlineAI.Api.Entities.Progress;

public class ProgressSnapshot
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly SnapshotDate { get; set; }

    // JSONB.
    public string? Metrics { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
