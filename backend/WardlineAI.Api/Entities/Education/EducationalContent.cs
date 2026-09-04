namespace WardlineAI.Api.Entities.Education;

public class EducationalContent
{
    public Guid Id { get; set; }
    public string Title { get; set; } = null!;
    public string? Slug { get; set; }

    // JSONB.
    public string Body { get; set; } = null!;

    // JSONB.
    public string? TargetModes { get; set; }

    public string? Category { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
