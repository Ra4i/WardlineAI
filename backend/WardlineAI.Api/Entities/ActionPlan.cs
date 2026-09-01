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

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public RiskAssessment RiskAssessment { get; set; } = null!;
    public User User { get; set; } = null!;
    public ICollection<ActionPlanTask> Tasks { get; set; } = [];
}
