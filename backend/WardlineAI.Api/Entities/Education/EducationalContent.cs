namespace WardlineAI.Api.Entities.Education;

public class EducationalContent
{
    public Guid Id { get; set; }
    public string Title { get; set; } = null!;
    public string? Slug { get; set; }
    public EducationalContentType ContentType { get; set; }

    public string Body { get; set; } = null!;

    public IReadOnlyList<string> TargetModes { get; set; } = [];

    public string? Category { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
