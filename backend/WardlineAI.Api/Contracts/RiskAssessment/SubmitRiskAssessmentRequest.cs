using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.RiskAssessment;

// A whole questionnaire in one request. There is no partial submit and no
// server-side draft: the in-progress questionnaire lives on the client until the
// user finishes it, so an abandoned run leaves nothing behind. Resumable
// assessments are deliberately not implemented.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SubmitRiskAssessmentRequest
{
    [JsonPropertyName("answers")]
    public List<SubmittedAnswer>? Answers { get; set; }
}

// Deliberately only the question and the chosen value. The dimension is not
// taken from the client — it is looked up from the question bank at submission
// time, because a client that could label its own answers could mislabel them,
// and the scoring service trusts these labels.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SubmittedAnswer
{
    [JsonPropertyName("questionId")]
    public string? QuestionId { get; set; }

    [JsonPropertyName("value")]
    public int? Value { get; set; }
}
