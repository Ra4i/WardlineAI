namespace WardlineAI.Maui.Services.RiskPrediction;

// Mirrors the API's risk-predictions contracts.

public sealed class RiskPredictions : IEquatable<RiskPredictions>
{
    public string Status { get; init; }
    public IReadOnlyList<RiskPredictionItem> Predictions { get; init; }
    public int EntryCount { get; init; }
    public int MinimumEntries { get; init; }
    public DateTimeOffset? GeneratedAt { get; init; }

    public RiskPredictions(string status, IReadOnlyList<RiskPredictionItem> predictions, int entryCount, int minimumEntries, DateTimeOffset? generatedAt)
    {
        Status = status;
        Predictions = predictions;
        EntryCount = entryCount;
        MinimumEntries = minimumEntries;
        GeneratedAt = generatedAt;
    }

    public bool Equals(RiskPredictions? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<IReadOnlyList<RiskPredictionItem>>.Default.Equals(Predictions, other.Predictions)
        && EqualityComparer<int>.Default.Equals(EntryCount, other.EntryCount)
        && EqualityComparer<int>.Default.Equals(MinimumEntries, other.MinimumEntries)
        && EqualityComparer<DateTimeOffset?>.Default.Equals(GeneratedAt, other.GeneratedAt);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictions);

    public override int GetHashCode() => HashCode.Combine(Status, Predictions, EntryCount, MinimumEntries, GeneratedAt);

    public override string ToString() =>
        $"RiskPredictions {{ Status = {Status}, Predictions = {Predictions}, EntryCount = {EntryCount}, MinimumEntries = {MinimumEntries}, GeneratedAt = {GeneratedAt} }}";

    public static bool operator ==(RiskPredictions? left, RiskPredictions? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictions? left, RiskPredictions? right) => !(left == right);
}

public sealed class RiskPredictionItem : IEquatable<RiskPredictionItem>
{
    public string Kind { get; init; }
    public string Statement { get; init; }
    public string Strategy { get; init; }

    public RiskPredictionItem(string kind, string statement, string strategy)
    {
        Kind = kind;
        Statement = statement;
        Strategy = strategy;
    }

    public bool Equals(RiskPredictionItem? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Kind, other.Kind)
        && EqualityComparer<string>.Default.Equals(Statement, other.Statement)
        && EqualityComparer<string>.Default.Equals(Strategy, other.Strategy);

    public override bool Equals(object? obj) => Equals(obj as RiskPredictionItem);

    public override int GetHashCode() => HashCode.Combine(Kind, Statement, Strategy);

    public override string ToString() => $"RiskPredictionItem {{ Kind = {Kind}, Statement = {Statement}, Strategy = {Strategy} }}";

    public static bool operator ==(RiskPredictionItem? left, RiskPredictionItem? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(RiskPredictionItem? left, RiskPredictionItem? right) => !(left == right);
}

// Whether there was enough diary to forecast from at all — the same
// distinction DiaryInsightStatuses draws, and for the same reason: "we looked
// and found no pattern" and "there is not enough diary yet" are opposite
// messages to someone three days in.
public static class RiskPredictionStatuses
{
    public const string Ok = "ok";
    public const string NotEnoughData = "not_enough_data";
}
