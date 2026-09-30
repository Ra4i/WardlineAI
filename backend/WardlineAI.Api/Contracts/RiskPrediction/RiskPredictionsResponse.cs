namespace WardlineAI.Api.Contracts.RiskPrediction;

public sealed class RiskPredictionsResponse : IEquatable<RiskPredictionsResponse>
{
    public string Status { get; init; }

    public string? Prediction { get; init; }
    public double? Confidence { get; init; }

    public string? Strategy { get; init; }

    public int DaysProvided { get; init; }
    public int MinimumDays { get; init; }

    public DateTimeOffset? GeneratedAt { get; init; }

    public RiskPredictionsResponse(
        string status,
        string? prediction,
        double? confidence,
        string? strategy,
        int daysProvided,
        int minimumDays,
        DateTimeOffset? generatedAt)
    {
        Status = status;
        Prediction = prediction;
        Confidence = confidence;
        Strategy = strategy;
        DaysProvided = daysProvided;
        MinimumDays = minimumDays;
        GeneratedAt = generatedAt;
    }

    public bool Equals(RiskPredictionsResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<string?>.Default.Equals(Prediction, other.Prediction)
        && EqualityComparer<double?>.Default.Equals(Confidence, other.Confidence)
        && EqualityComparer<string?>.Default.Equals(Strategy, other.Strategy)
        && EqualityComparer<int>.Default.Equals(DaysProvided, other.DaysProvided)
        && EqualityComparer<int>.Default.Equals(MinimumDays, other.MinimumDays)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictionsResponse);

    public override int GetHashCode() =>
        HashCode.Combine(Status, Prediction, Confidence, Strategy, DaysProvided, MinimumDays, GeneratedAt);

    public override string ToString() =>
        $"RiskPredictionsResponse {{ Status = {Status}, Prediction = {Prediction}, Confidence = {Confidence}, "
        + $"Strategy = {Strategy}, DaysProvided = {DaysProvided}, MinimumDays = {MinimumDays}, "
        + $"GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(RiskPredictionsResponse? left, RiskPredictionsResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictionsResponse? left, RiskPredictionsResponse? right) => !(left == right);
}
