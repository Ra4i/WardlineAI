namespace WardlineAI.Api.Contracts.RiskPrediction;

// What GET /risk-predictions returns.
//
// Always a 200, never a 404 — the same arrangement as DiaryInsightsResponse
// and for the same reason: a person with no forecast yet has not asked for
// something that does not exist, they have a diary too short to forecast
// from, which is where everyone starts.
//
// A single classification, not a list — see RiskPredictions' own header for
// why this shape differs from DiaryInsightsResponse's several-independent-
// insights one.
public sealed class RiskPredictionsResponse : IEquatable<RiskPredictionsResponse>
{
    // "ok" or "not_enough_data" — see RiskPredictionStatuses.
    public string Status { get; init; }

    // One of RiskPredictionCategories, or null on a not-enough-data reading
    // — never a low-confidence guess presented as fact.
    public string? Prediction { get; init; }
    public double? Confidence { get; init; }

    // What to try about it. Set whenever Prediction is.
    public string? Strategy { get; init; }

    // How many diary days the forecast was drawn from, and how many are
    // needed. Both come from the AI service, so the screen can say how much
    // more is needed without this backend holding a second copy of a number
    // it does not decide.
    public int DaysProvided { get; init; }
    public int MinimumDays { get; init; }

    // When the forecast was taken, or null if none ever has been.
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
