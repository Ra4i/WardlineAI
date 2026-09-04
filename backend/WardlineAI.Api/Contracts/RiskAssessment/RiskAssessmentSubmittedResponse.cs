using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.RiskAssessment;

// A stored assessment and, when the AI service could score it in the same
// request, its score.
//
// Scored is what the client branches on rather than testing Score for null:
// "not scored yet" is a state the user is shown and can retry from, and it
// should not be inferred from an absent field.
//
// Score and Level are null exactly when Scored is false. Nothing plausible is
// invented to fill them — an unscored assessment has no risk level, and the
// retry state says so.
public sealed record RiskAssessmentSubmittedResponse(
    [property: JsonPropertyName("assessmentId")] string AssessmentId,
    [property: JsonPropertyName("scored")] bool Scored,
    [property: JsonPropertyName("score")] int? Score,
    [property: JsonPropertyName("level")] string? Level);
