namespace WardlineAI.Maui.Services.RiskPrediction;

// What GET /risk-predictions returns: one classification, not a list.
// Prediction, Confidence and Strategy are set only when Status is "ok".
public sealed class RiskPredictions : IEquatable<RiskPredictions>
{
    public string Status { get; init; }

    // "stable", "elevated_risk" or "high_risk". A wire value, never shown.
    public string? Prediction { get; init; }
    public double? Confidence { get; init; }

    // The server's Bulgarian text for that classification; what the card shows.
    public string? Strategy { get; init; }

    public int DaysProvided { get; init; }
    public int MinimumDays { get; init; }
    public DateTimeOffset? GeneratedAt { get; init; }

    public RiskPredictions(string status, string? prediction, double? confidence, string? strategy, int daysProvided, int minimumDays, DateTimeOffset? generatedAt)
    {
        Status = status;
        Prediction = prediction;
        Confidence = confidence;
        Strategy = strategy;
        DaysProvided = daysProvided;
        MinimumDays = minimumDays;
        GeneratedAt = generatedAt;
    }

    public bool Equals(RiskPredictions? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<string?>.Default.Equals(Prediction, other.Prediction)
        && EqualityComparer<double?>.Default.Equals(Confidence, other.Confidence)
        && EqualityComparer<string?>.Default.Equals(Strategy, other.Strategy)
        && EqualityComparer<int>.Default.Equals(DaysProvided, other.DaysProvided)
        && EqualityComparer<int>.Default.Equals(MinimumDays, other.MinimumDays)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictions);

    public override int GetHashCode() =>
        HashCode.Combine(Status, Prediction, Confidence, Strategy, DaysProvided, MinimumDays, GeneratedAt);

    public override string ToString() =>
        $"RiskPredictions {{ Status = {Status}, Prediction = {Prediction}, Confidence = {Confidence}, Strategy = {Strategy}, DaysProvided = {DaysProvided}, MinimumDays = {MinimumDays}, GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(RiskPredictions? left, RiskPredictions? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictions? left, RiskPredictions? right) => !(left == right);
}

public static class RiskPredictionStatuses
{
    public const string Ok = "ok";
    public const string NotEnoughData = "not_enough_data";
}
