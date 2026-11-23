using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Admin;

// One shape per content type, matching what the MAUI client already reads with
// TryGetProperty (Pages/Education/EducationItemPage.cs) and what SeedData
// authored by hand. These are the authority for what a body may contain:
// JsonUnmappedMemberHandling.Disallow makes an unknown field an error rather
// than something that reaches the database and then the client, and the admin
// API stores the re-serialized DTO rather than the bytes it was sent, so a
// stored body cannot contain anything this file does not name.
//
// The drug A–Z (substance) is deliberately absent: those rows belong to
// SubstanceContentSeeder, which rewrites them from substances.json on every
// startup, so an admin edit would be reverted. AdminEducationValidator refuses
// that type outright instead.
public static class EducationBodyLimits
{
    public const int MaxTitle = 255;
    public const int MaxSlug = 255;
    public const int MaxCategory = 128;
    public const int MaxDisplayOrder = 100_000;

    // The canonical JSON, measured in UTF-8 bytes after re-serialization.
    public const int MaxBodyBytes = 64 * 1024;

    public const int MaxUrl = 2048;
    public const int MaxDurationSeconds = 24 * 60 * 60;

    public const int MaxParagraphs = 100;
    public const int MaxParagraph = 4000;

    public const int MaxSteps = 50;
    public const int MaxQuestions = 50;
    public const int MaxPrompt = 1000;

    public const int MinChoices = 2;
    public const int MaxChoices = 10;
    public const int MaxChoice = 500;

    public const int MaxQuote = 2000;
    public const int MaxAuthor = 255;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record VideoBody(string? Url, int DurationSeconds);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StoryBody(IReadOnlyList<string>? Paragraphs);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SimulationStep(string? Prompt, IReadOnlyList<string>? Choices);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SimulationBody(IReadOnlyList<SimulationStep>? Steps);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QuizQuestion(string? Prompt, IReadOnlyList<string>? Options, int CorrectIndex);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QuizBody(IReadOnlyList<QuizQuestion>? Questions);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TestimonialBody(string? Quote, string? Author);
