namespace WardlineAI.Api.Entities.RiskPrediction;

using UserEntity = WardlineAI.Api.Entities.User;

// What the trained risk predictor (TASK-036/042) last made of someone's
// diary, chat and task history together.
//
// One row per user, replaced each time the forecast runs — the same shape as
// DiaryInsights (TASK-015), and deliberately its own table rather than a
// column added to that one: the two are independently tunable features that
// happen to read some of the same diary rows, refreshed on different signals
// and different cadences, and a shared row would make refreshing one silently
// touch the freshness of the other. "Reuse the diary-insights store" is
// honoured at the pattern level — one current reading per user, replaced
// rather than accumulated, staleness read off GeneratedAt — without coupling
// the two tables together, which is what the "must not break diary insights"
// requirement rules out doing any other way.
//
// A single classification, not a list: unlike DiaryInsights (several
// independent pattern detectors, each free to fire or not), the trained
// model resolves a bundle to exactly one of RiskPredictionCategories at a
// time, with the confidence it assigned that call — see
// AiServiceClient.PredictRiskAsync and app/risk_predictor.py.
public class RiskPredictions
{
    public Guid Id { get; set; }

    // Unique: one current forecast per person, enforced the same way
    // DiaryInsights enforces it — two forecasts racing to store a first
    // result cannot leave two rows behind.
    public Guid UserId { get; set; }

    // Whether there was enough diary to forecast from at all — see
    // RiskPredictionStatuses. Diary is the only source with a craving value,
    // so this gate is about diary alone even though chat and task signals
    // also went into the request.
    public string Status { get; set; } = RiskPredictionStatuses.NotEnoughData;

    // How many diary days the forecast read, and how many it needs. Both
    // come from the AI service, which owns the threshold — stored so the
    // client can say how much more is needed without this backend holding a
    // second copy of a number it does not decide.
    public int DaysProvided { get; set; }
    public int MinimumDays { get; set; }

    // The classification itself — one of RiskPredictionCategories — and how
    // confident the model was in it. Both null on a not-enough-data reading;
    // never a low-confidence guess dressed up as a fact.
    public string? Prediction { get; set; }
    public double? Confidence { get; set; }

    // What to try about it. Not optional whenever Prediction is set: this app
    // does not tell someone a forecast about their own days and then leave
    // them holding it.
    public string? Strategy { get; set; }

    // When this forecast was produced — what makes a superseded one
    // recognisable as superseded, the same reason DiaryInsights.GeneratedAt
    // exists.
    public DateTimeOffset GeneratedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    public bool IsStaleAt(DateTimeOffset now, TimeSpan interval) =>
        GeneratedAt <= now - interval;
}

// Whether the AI service had enough diary to forecast from.
public static class RiskPredictionStatuses
{
    public const string Ok = "ok";

    // Fewer diary entries than the AI service needs, regardless of how much
    // chat or task history came with them. The client says so in words —
    // never a low-confidence guess presented as fact.
    public const string NotEnoughData = "not_enough_data";

    public static readonly string[] All = [Ok, NotEnoughData];

    public static bool IsKnown(string? status) => All.Contains(status);
}

// The trained model's fixed taxonomy — see app/risk_predictor_labels.RISK_CATEGORIES,
// ordered low to high the same way there. Kept here as the one place this
// backend spells them, the same reasoning RiskPredictionStatuses documents
// for itself.
public static class RiskPredictionCategories
{
    public const string Stable = "stable";
    public const string ElevatedRisk = "elevated_risk";
    public const string HighRisk = "high_risk";

    public static readonly string[] All = [Stable, ElevatedRisk, HighRisk];

    public static bool IsKnown(string? category) => All.Contains(category);
}
