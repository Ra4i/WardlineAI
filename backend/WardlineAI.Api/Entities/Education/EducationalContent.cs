namespace WardlineAI.Api.Entities.Education;

// One item in the content library — TASK-029. Rows, not C#, so the library
// can grow or be reworded without a client release, the same reasoning
// Badge, RiskAssessmentQuestion and ChallengeTemplate already follow for
// their own libraries.
public class EducationalContent
{
    public Guid Id { get; set; }
    public string Title { get; set; } = null!;
    public string? Slug { get; set; }
    public EducationalContentType ContentType { get; set; }

    // JSONB. The shape varies by ContentType — a video's body is a URL and a
    // duration, a quiz's is a list of questions with answers — so this is
    // deliberately untyped in C#, the same reasoning ActionPlan.Structure and
    // ChallengeTemplate.Conditions stay raw JSON rather than one C# shape
    // forced to fit every case.
    public string Body { get; set; } = null!;

    public IReadOnlyList<string> TargetModes { get; set; } = [];

    public string? Category { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
