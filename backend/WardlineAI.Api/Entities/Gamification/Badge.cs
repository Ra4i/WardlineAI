namespace WardlineAI.Api.Entities;

public class Badge
{
    public Guid Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? IconUrl { get; set; }

    // JSONB.
    public string? Conditions { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<UserBadge> UserBadges { get; set; } = [];
}
