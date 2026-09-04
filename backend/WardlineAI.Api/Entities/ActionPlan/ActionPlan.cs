namespace WardlineAI.Api.Entities;

public class ActionPlan
{
    public Guid Id { get; set; }
    public Guid RiskAssessmentId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = null!;
    public string Status { get; set; } = null!;

    // JSONB.
    public string? Structure { get; set; }

    // When adaptation last appended tasks to this plan, or null if it never
    // has. What keeps the nightly job from appending a second batch when it is
    // run twice in a night — a retried deployment, or a manual trigger an hour
    // after the schedule.
    public DateTimeOffset? LastAdaptedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public RiskAssessment RiskAssessment { get; set; } = null!;
    public User User { get; set; } = null!;
    public ICollection<ActionPlanTask> Tasks { get; set; } = [];
}
