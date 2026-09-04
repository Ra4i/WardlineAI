using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskAssessment;

// The wire contract with the Python AI service's POST /score-risk.
//
// Deliberately a separate shape from the API's own contracts: this is a call
// between two services, and letting the client-facing DTOs double as it would
// mean a change to either end could silently reshape the other.

public sealed record ScoreRiskRequest(
    [property: JsonPropertyName("answers")] IReadOnlyList<ScoreRiskAnswer> Answers);

// The stored answer, forwarded whole. The dimension is the part the scorer
// reads; questionId and label go along because they cost nothing and make a
// request loggable on the AI service's side without a lookup back here.
public sealed record ScoreRiskAnswer(
    [property: JsonPropertyName("questionId")] string QuestionId,
    [property: JsonPropertyName("dimension")] string Dimension,
    [property: JsonPropertyName("value")] int Value,
    [property: JsonPropertyName("label")] string Label);

// What comes back. The breakdown is per-dimension detail explaining the score;
// it is not persisted, because the method is deterministic and the same answers
// recompute it exactly. Modelled here rather than ignored so the contract is
// visible, and so a future clinical-review screen has something to bind to.
public sealed record RiskScoreResult(
    [property: JsonPropertyName("score")] int Score,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("breakdown")] IReadOnlyDictionary<string, RiskScoreDimension>? Breakdown);

public sealed record RiskScoreDimension(
    [property: JsonPropertyName("answered")] int Answered,
    [property: JsonPropertyName("rawScore")] int RawScore,
    [property: JsonPropertyName("maxScore")] int MaxScore,
    [property: JsonPropertyName("ratio")] double? Ratio,
    [property: JsonPropertyName("configuredWeight")] double ConfiguredWeight,
    [property: JsonPropertyName("effectiveWeight")] double EffectiveWeight,
    [property: JsonPropertyName("contribution")] double Contribution);
