using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.RiskAssessment;

// Mirrors the API's risk-assessment contracts.
//
// There is deliberately no copy of the questionnaire in the client — not the
// wording, not the options, not even how many questions there are. All of it
// arrives from GET /risk-assessment/questions, which is what lets the question
// bank be edited in the database without shipping a new build.

public sealed record QuestionnaireResponse(
    [property: JsonPropertyName("questions")] IReadOnlyList<Question> Questions);

public sealed record Question(
    [property: JsonPropertyName("id")] string Id,

    // Carried through but never interpreted here: scoring is the AI service's
    // job. The client shows the question and sends back the chosen value.
    [property: JsonPropertyName("dimension")] string Dimension,

    [property: JsonPropertyName("prompt")] string Prompt,

    // "scale" or "choice". Both are answered by picking one option, so both
    // render the same way today; the field exists so a later kind that needs
    // different chrome does not need a contract change.
    [property: JsonPropertyName("kind")] string Kind,

    [property: JsonPropertyName("options")] IReadOnlyList<QuestionOption> Options);

public sealed record QuestionOption(
    [property: JsonPropertyName("value")] int Value,
    [property: JsonPropertyName("label")] string Label);

// The whole questionnaire, posted once. Note what is absent: the dimension.
// The API looks that up from the bank rather than trusting what a client claims
// its own answer measures.
public sealed record SubmitAssessmentRequest(
    [property: JsonPropertyName("answers")] IReadOnlyList<SubmittedAnswer> Answers);

public sealed record SubmittedAnswer(
    [property: JsonPropertyName("questionId")] string QuestionId,
    [property: JsonPropertyName("value")] int Value);

// What came back from a submission, or from a retry of its scoring.
//
// Scored is what the page branches on rather than testing Score for null: "not
// scored yet" is a state the user is shown and can retry from, and inferring it
// from an absent field would make a parsing change look like a pending score.
public sealed record SubmittedAssessmentResponse(
    [property: JsonPropertyName("assessmentId")] string AssessmentId,
    [property: JsonPropertyName("scored")] bool Scored,
    [property: JsonPropertyName("score")] int? Score,
    [property: JsonPropertyName("level")] string? Level);

// The three levels the AI service can return. Spelled here only so the page can
// put a Bulgarian word on one — nothing in the client decides what a level
// means, and an unrecognised one is shown as "not ready" rather than guessed at.
public static class RiskLevels
{
    public const string Low = "low";
    public const string Moderate = "moderate";
    public const string High = "high";

    public static string? LabelFor(string? level) => level switch
    {
        Low => "Нисък риск",
        Moderate => "Умерен риск",
        High => "Висок риск",
        _ => null,
    };
}
