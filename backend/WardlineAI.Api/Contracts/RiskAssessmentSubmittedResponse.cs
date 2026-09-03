using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts;

// Just the id. Scoring is TASK-011, so there is deliberately no risk level or
// score here to report yet — and none invented to fill the space.
public sealed record RiskAssessmentSubmittedResponse(
    [property: JsonPropertyName("assessmentId")] string AssessmentId);
