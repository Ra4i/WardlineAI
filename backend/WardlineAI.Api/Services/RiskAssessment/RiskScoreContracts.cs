using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskAssessment;

// The wire contract with the Python AI service's POST /score-risk.
//
// Deliberately a separate shape from the API's own contracts: this is a call
// between two services, and letting the client-facing DTOs double as it would
// mean a change to either end could silently reshape the other.

public sealed class ScoreRiskRequest : IEquatable<ScoreRiskRequest>
{
    [JsonPropertyName("answers")] public IReadOnlyList<ScoreRiskAnswer> Answers { get; init; }

    public ScoreRiskRequest(IReadOnlyList<ScoreRiskAnswer> answers)
    {
        Answers = answers;
    }

    public bool Equals(ScoreRiskRequest? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<ScoreRiskAnswer>>.Default.Equals(Answers, other.Answers);

    public override bool Equals(object? obj) => Equals(obj as ScoreRiskRequest);

    public override int GetHashCode() => HashCode.Combine(Answers);

    public override string ToString() =>
        $"ScoreRiskRequest {{ Answers = {Answers} }}";

    public static bool operator ==(ScoreRiskRequest? left, ScoreRiskRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ScoreRiskRequest? left, ScoreRiskRequest? right) => !(left == right);
}

// The stored answer, forwarded whole. The dimension is the part the scorer
// reads; questionId and label go along because they cost nothing and make a
// request loggable on the AI service's side without a lookup back here.
public sealed class ScoreRiskAnswer : IEquatable<ScoreRiskAnswer>
{
    [JsonPropertyName("questionId")] public string QuestionId { get; init; }
    [JsonPropertyName("dimension")] public string Dimension { get; init; }
    [JsonPropertyName("value")] public int Value { get; init; }
    [JsonPropertyName("label")] public string Label { get; init; }

    public ScoreRiskAnswer(string questionId, string dimension, int value, string label)
    {
        QuestionId = questionId;
        Dimension = dimension;
        Value = value;
        Label = label;
    }

    public bool Equals(ScoreRiskAnswer? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(QuestionId, other.QuestionId)
        && EqualityComparer<string>.Default.Equals(Dimension, other.Dimension)
        && EqualityComparer<int>.Default.Equals(Value, other.Value)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as ScoreRiskAnswer);

    public override int GetHashCode() => HashCode.Combine(QuestionId, Dimension, Value, Label);

    public override string ToString() =>
        $"ScoreRiskAnswer {{ QuestionId = {QuestionId}, Dimension = {Dimension}, Value = {Value}, Label = {Label} }}";

    public static bool operator ==(ScoreRiskAnswer? left, ScoreRiskAnswer? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ScoreRiskAnswer? left, ScoreRiskAnswer? right) => !(left == right);
}

// What comes back. The breakdown is per-dimension detail explaining the score;
// it is not persisted, because the method is deterministic and the same answers
// recompute it exactly. Modelled here rather than ignored so the contract is
// visible, and so a future clinical-review screen has something to bind to.
public sealed class RiskScoreResult : IEquatable<RiskScoreResult>
{
    [JsonPropertyName("score")] public int Score { get; init; }
    [JsonPropertyName("level")] public string Level { get; init; }
    [JsonPropertyName("breakdown")] public IReadOnlyDictionary<string, RiskScoreDimension>? Breakdown { get; init; }

    public RiskScoreResult(int score, string level, IReadOnlyDictionary<string, RiskScoreDimension>? breakdown)
    {
        Score = score;
        Level = level;
        Breakdown = breakdown;
    }

    public bool Equals(RiskScoreResult? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(Score, other.Score)
        && EqualityComparer<string>.Default.Equals(Level, other.Level)
        && EqualityComparer<IReadOnlyDictionary<string, RiskScoreDimension>?>.Default.Equals(Breakdown, other.Breakdown);

    public override bool Equals(object? obj) => Equals(obj as RiskScoreResult);

    public override int GetHashCode() => HashCode.Combine(Score, Level, Breakdown);

    public override string ToString() =>
        $"RiskScoreResult {{ Score = {Score}, Level = {Level}, Breakdown = {Breakdown} }}";

    public static bool operator ==(RiskScoreResult? left, RiskScoreResult? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskScoreResult? left, RiskScoreResult? right) => !(left == right);
}

public sealed class RiskScoreDimension : IEquatable<RiskScoreDimension>
{
    [JsonPropertyName("answered")] public int Answered { get; init; }
    [JsonPropertyName("rawScore")] public int RawScore { get; init; }
    [JsonPropertyName("maxScore")] public int MaxScore { get; init; }
    [JsonPropertyName("ratio")] public double? Ratio { get; init; }
    [JsonPropertyName("configuredWeight")] public double ConfiguredWeight { get; init; }
    [JsonPropertyName("effectiveWeight")] public double EffectiveWeight { get; init; }
    [JsonPropertyName("contribution")] public double Contribution { get; init; }

    public RiskScoreDimension(
        int answered,
        int rawScore,
        int maxScore,
        double? ratio,
        double configuredWeight,
        double effectiveWeight,
        double contribution)
    {
        Answered = answered;
        RawScore = rawScore;
        MaxScore = maxScore;
        Ratio = ratio;
        ConfiguredWeight = configuredWeight;
        EffectiveWeight = effectiveWeight;
        Contribution = contribution;
    }

    public bool Equals(RiskScoreDimension? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(Answered, other.Answered)
        && EqualityComparer<int>.Default.Equals(RawScore, other.RawScore)
        && EqualityComparer<int>.Default.Equals(MaxScore, other.MaxScore)
        && EqualityComparer<double?>.Default.Equals(Ratio, other.Ratio)
        && EqualityComparer<double>.Default.Equals(ConfiguredWeight, other.ConfiguredWeight)
        && EqualityComparer<double>.Default.Equals(EffectiveWeight, other.EffectiveWeight)
        && EqualityComparer<double>.Default.Equals(Contribution, other.Contribution);

    public override bool Equals(object? obj) => Equals(obj as RiskScoreDimension);

    public override int GetHashCode() => HashCode.Combine(Answered, RawScore, MaxScore, Ratio, ConfiguredWeight, EffectiveWeight, Contribution);

    public override string ToString() =>
        $"RiskScoreDimension {{ Answered = {Answered}, RawScore = {RawScore}, MaxScore = {MaxScore}, Ratio = {Ratio}, "
        + $"ConfiguredWeight = {ConfiguredWeight}, EffectiveWeight = {EffectiveWeight}, Contribution = {Contribution} }}";

    public static bool operator ==(RiskScoreDimension? left, RiskScoreDimension? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskScoreDimension? left, RiskScoreDimension? right) => !(left == right);
}
