namespace WardlineAI.Api.Entities;

public class ActionPlanTask
{
    public Guid Id { get; set; }
    public Guid ActionPlanId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsCompleted { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ActionPlan ActionPlan { get; set; } = null!;
}
