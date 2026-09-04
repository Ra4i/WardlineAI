namespace WardlineAI.Api.Entities.ActionPlan;

using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;

public class ActionPlanTask
{
    public Guid Id { get; set; }
    public Guid ActionPlanId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }

    // Which template in the AI service's library this task came from, and what
    // it is about. Both nullable: rows created before adaptation existed carry
    // neither, and the AI service is written to adapt without them.
    //
    // Stored on the row rather than read back out of the plan's structure
    // document, because adaptation reads a user's history across plans and
    // matching a title against a JSON blob would break the first time a
    // template was reworded.
    public string? TemplateId { get; set; }
    public string? Tag { get; set; }

    public bool IsCompleted { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ActionPlanEntity ActionPlan { get; set; } = null!;
}
