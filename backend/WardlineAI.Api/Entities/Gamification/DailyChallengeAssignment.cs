namespace WardlineAI.Api.Entities.Gamification;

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
