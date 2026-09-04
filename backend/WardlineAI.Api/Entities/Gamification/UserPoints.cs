namespace WardlineAI.Api.Entities.Gamification;

public class UserPoints
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int TotalPoints { get; set; }
    public int Level { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
