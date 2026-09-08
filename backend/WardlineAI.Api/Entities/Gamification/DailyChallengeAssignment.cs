namespace WardlineAI.Api.Entities.Gamification;

// One challenge template assigned to one user for one day — TASK-027.
//
// Progress counts how many times the mapped event has fired for this
// assignment today; IsCompleted flips once Progress reaches the template's
// RequiredCount. Kept per-assignment rather than recomputed from the day's
// events on every read, the same reasoning ActionPlanTask's own IsCompleted
// flag follows: a completion is a fact recorded when it happened, not a
// query answered fresh each time.
public class DailyChallengeAssignment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ChallengeTemplateId { get; set; }
    public DateOnly AssignedDate { get; set; }
    public int Progress { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
    public ChallengeTemplate ChallengeTemplate { get; set; } = null!;
}
