namespace WardlineAI.Api.Entities.RiskAssessment;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using UserEntity = WardlineAI.Api.Entities.User;

public class RiskAssessment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string RiskLevel { get; set; } = null!;
    public int? Score { get; set; }

    // JSONB.
    public string? Answers { get; set; }

    public string? Notes { get; set; }
    public DateTimeOffset AssessedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;
    public ICollection<ActionPlanEntity> ActionPlans { get; set; } = [];
}
