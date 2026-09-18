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
public sealed class RiskAssessmentSubmittedResponse : IEquatable<RiskAssessmentSubmittedResponse>
{
    public string AssessmentId { get; init; }
    public bool Scored { get; init; }
    public int? Score { get; init; }
    public string? Level { get; init; }

    public RiskAssessmentSubmittedResponse(string assessmentId, bool scored, int? score, string? level)
    {
        AssessmentId = assessmentId;
        Scored = scored;
        Score = score;
        Level = level;
    }

    public bool Equals(RiskAssessmentSubmittedResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(AssessmentId, other.AssessmentId)
        && EqualityComparer<bool>.Default.Equals(Scored, other.Scored)
        && EqualityComparer<int?>.Default.Equals(Score, other.Score)
        && EqualityComparer<string?>.Default.Equals(Level, other.Level);

    public override bool Equals(object? obj) => Equals(obj as RiskAssessmentSubmittedResponse);

    public override int GetHashCode() => HashCode.Combine(AssessmentId, Scored, Score, Level);

    public override string ToString() =>
        $"RiskAssessmentSubmittedResponse {{ AssessmentId = {AssessmentId}, Scored = {Scored}, Score = {Score}, Level = {Level} }}";

    public static bool operator ==(RiskAssessmentSubmittedResponse? left, RiskAssessmentSubmittedResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskAssessmentSubmittedResponse? left, RiskAssessmentSubmittedResponse? right) => !(left == right);
}
