namespace WardlineAI.Api.Entities.Gamification;

public class ChallengeTemplate
{
    public Guid Id { get; set; }
    public string Code { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Description { get; set; }

    public ChallengeEventType CompletionEvent { get; set; }
    public int RequiredCount { get; set; } = 1;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<DailyChallengeAssignment> Assignments { get; set; } = [];
}
