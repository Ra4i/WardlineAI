namespace WardlineAI.Api.Entities.Gamification;

public class UserBadge
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid BadgeId { get; set; }
    public DateTimeOffset AwardedAt { get; set; }

    public User User { get; set; } = null!;
    public Badge Badge { get; set; } = null!;
}
