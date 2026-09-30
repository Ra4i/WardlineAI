namespace WardlineAI.Api.Entities.ActionPlan;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;

public class ActionPlanTask
{
    public Guid Id { get; set; }
    public Guid ActionPlanId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }

    public string? TemplateId { get; set; }
    public string? Tag { get; set; }

    public bool IsCompleted { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ActionPlanEntity ActionPlan { get; set; } = null!;
}
