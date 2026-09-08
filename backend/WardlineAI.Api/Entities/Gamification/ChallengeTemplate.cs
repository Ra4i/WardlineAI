namespace WardlineAI.Api.Entities.Gamification;

// One entry in the daily-challenge library — TASK-027. Rows, not C#, so the
// set of possible challenges can be extended or reworded without
// redeploying, the same reasoning Badge and RiskAssessmentQuestion already
// follow for their own libraries.
public class ChallengeTemplate
{
    public Guid Id { get; set; }
    public string Code { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Description { get; set; }

    // Which event completes this challenge, and how many times it must fire
    // on the assigned day. Declarative: ChallengeCompletionService switches
    // on the event type itself, never on a specific challenge's code — a
    // template that reuses an existing event type needs no code change.
    public ChallengeEventType CompletionEvent { get; set; }
    public int RequiredCount { get; set; } = 1;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<DailyChallengeAssignment> Assignments { get; set; } = [];
}
