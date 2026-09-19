using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.RiskAssessment;

// ScoringService's result, and the per-dimension breakdown behind it.
//
// This used to be the wire contract with the Python AI service's POST
// /score-risk; TASK-011's scoring is now this backend's own ScoringService,
// computed in-process rather than deserialized off an HTTP response. The
// JsonPropertyName attributes stay even though nothing serializes this type
// over HTTP any more (TASK-012 moved plan generation in-process too, the
// last remaining consumer of RiskScoreDimension outside this file — see
// PlanGeneratorService.Generate) — removing them buys nothing and a future
// clinical-review screen may still want this shape wire-ready.

// What ScoringService.Score returns. The breakdown is per-dimension detail
// explaining the score; it is not persisted, because the method is
// deterministic and the same answers recompute it exactly. Modelled here
// rather than discarded so the contract is visible, and so a future
// clinical-review screen has something to bind to.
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
