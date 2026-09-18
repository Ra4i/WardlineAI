namespace WardlineAI.Api.Contracts.RiskPrediction;

// What GET /risk-predictions returns.
//
// Always a 200, never a 404 — the same arrangement as DiaryInsightsResponse
// and for the same reason: a person with no forecast yet has not asked for
// something that does not exist, they have a diary too short to forecast
// from, which is where everyone starts.
public sealed class RiskPredictionsResponse : IEquatable<RiskPredictionsResponse>
{
    // "ok" or "not_enough_data" — see RiskPredictionStatuses.
    public string Status { get; init; }

    // The forecasts, newest reading, strongest first. Legitimately empty on
    // an "ok" status: a bundle with no correlation in it is the ordinary
    // case, and filling the space with an invented one is the one thing this
    // feature must never do.
    public IReadOnlyList<RiskPredictionResponse> Predictions { get; init; }

    // How many diary entries the forecast was drawn from, and how many are
    // needed. Both come from the AI service, so the screen can say how much
    // more is needed without this backend holding a second copy of a number
    // it does not decide.
    public int EntryCount { get; init; }
    public int MinimumEntries { get; init; }

    // When the forecast was taken, or null if none ever has been.
    public DateTimeOffset? GeneratedAt { get; init; }

    public RiskPredictionsResponse(
        string status,
        IReadOnlyList<RiskPredictionResponse> predictions,
        int entryCount,
        int minimumEntries,
        DateTimeOffset? generatedAt)
    {
        Status = status;
        Predictions = predictions;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        GeneratedAt = generatedAt;
    }

    public bool Equals(RiskPredictionsResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<IReadOnlyList<RiskPredictionResponse>>.Default.Equals(Predictions, other.Predictions)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictionsResponse);

    public override int GetHashCode() => HashCode.Combine(Status, Predictions, EntryCount, MinimumEntries, GeneratedAt);

    public override string ToString() =>
        $"RiskPredictionsResponse {{ Status = {Status}, Predictions = {Predictions}, EntryCount = {EntryCount}, "
        + $"MinimumEntries = {MinimumEntries}, GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(RiskPredictionsResponse? left, RiskPredictionsResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictionsResponse? left, RiskPredictionsResponse? right) => !(left == right);
}

public sealed class RiskPredictionResponse : IEquatable<RiskPredictionResponse>
{
    public string Kind { get; init; }
    public string Statement { get; init; }
    public string Strategy { get; init; }

    public RiskPredictionResponse(string kind, string statement, string strategy)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
    }

    public bool Equals(RiskPredictionResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictionResponse);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy);

    public override string ToString() => $"RiskPredictionResponse {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy} }}";

    public static bool operator ==(RiskPredictionResponse? left, RiskPredictionResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictionResponse? left, RiskPredictionResponse? right) => !(left == right);
}
