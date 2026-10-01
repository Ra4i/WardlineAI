namespace WardlineAI.Api.Entities.RiskPrediction;

using UserEntity = WardlineAI.Api.Entities.User;

public class RiskPredictions
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Status { get; set; } = RiskPredictionStatuses.NotEnoughData;

    public int DaysProvided { get; set; }
    public int MinimumDays { get; set; }

    public string? Prediction { get; set; }
    public double? Confidence { get; set; }

    public string? Strategy { get; set; }

    public DateTimeOffset GeneratedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    public bool IsStaleAt(DateTimeOffset now, TimeSpan interval) =>
        GeneratedAt <= now - interval;
}

public static class RiskPredictionStatuses
{
    public const string Ok = "ok";

    public const string NotEnoughData = "not_enough_data";

    public static readonly string[] All = [Ok, NotEnoughData];

    public static bool IsKnown(string? status) => All.Contains(status);
}

public static class RiskPredictionCategories
{
    public const string Stable = "stable";
    public const string ElevatedRisk = "elevated_risk";
    public const string HighRisk = "high_risk";

    public static readonly string[] All = [Stable, ElevatedRisk, HighRisk];

    public static bool IsKnown(string? category) => All.Contains(category);
}
