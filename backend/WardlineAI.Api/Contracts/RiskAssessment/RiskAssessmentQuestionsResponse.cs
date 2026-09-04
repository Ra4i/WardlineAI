using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.RiskAssessment;

// The questionnaire as the client renders it. The client holds no copy of the
// wording, so editing the bank in the database changes the app without shipping
// a new build — which is the whole point of storing it as data.
public sealed record RiskAssessmentQuestionsResponse(
    // What a submission for this set must satisfy: every one of these ids, and
    // nothing else. Sent so the client can validate before it posts rather than
    // discovering a gap in a 400.
    [property: JsonPropertyName("questions")] IReadOnlyList<QuestionResponse> Questions);

public sealed record QuestionResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("dimension")] string Dimension,
    [property: JsonPropertyName("prompt")] string Prompt,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("options")] IReadOnlyList<QuestionOptionResponse> Options);

public sealed record QuestionOptionResponse(
    [property: JsonPropertyName("value")] int Value,
    [property: JsonPropertyName("label")] string Label);
