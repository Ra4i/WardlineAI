namespace WardlineAI.Api.Entities.ActionPlan;

using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;
using UserEntity = WardlineAI.Api.Entities.User;

public class ActionPlan
{
    public Guid Id { get; set; }
    public Guid RiskAssessmentId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = null!;
    public string Status { get; set; } = null!;

    public string? Structure { get; set; }

    public DateTimeOffset? LastAdaptedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public RiskAssessmentEntity RiskAssessment { get; set; } = null!;
    public UserEntity User { get; set; } = null!;
    public ICollection<ActionPlanTask> Tasks { get; set; } = [];
}
