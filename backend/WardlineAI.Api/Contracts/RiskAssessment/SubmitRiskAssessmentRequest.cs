using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.RiskAssessment;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SubmitRiskAssessmentRequest
{
    public List<SubmittedAnswer>? Answers { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SubmittedAnswer
{
    public string? QuestionId { get; set; }

    public int? Value { get; set; }
}
