namespace WardlineAI.Api.Services.RiskAssessment;

public sealed class ScoringService
{
    public const int AnswerScaleMin = 0;
    public const int AnswerScaleMax = 3;

    // Weights sum to 1.0.
    public static readonly IReadOnlyDictionary<string, decimal> DimensionWeights =
        new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            [RiskDimensions.SubstanceUseFrequency] = 0.30m,
            [RiskDimensions.DepressiveSymptoms] = 0.20m,
            [RiskDimensions.MentalState] = 0.18m,
            [RiskDimensions.FamilyEnvironment] = 0.12m,
            [RiskDimensions.SchoolProblems] = 0.10m,
            [RiskDimensions.SocialContacts] = 0.10m,
        };

    public const int ScoreMin = 0;
    public const int ScoreMax = 100;

    // Ordered high to low: LevelFor returns the first threshold the score reaches.
    public static readonly IReadOnlyList<(int Threshold, string Level)> LevelThresholds =
    [
        (60, RiskLevels.High),
        (30, RiskLevels.Moderate),
        (ScoreMin, RiskLevels.Low),
    ];

    public RiskScoreResult Score(IReadOnlyList<StoredAnswer> answers)
    {
        if (answers.Count == 0)
        {
            throw new ScoringException("No answers were supplied.");
        }

        var totals = DimensionWeights.Keys.ToDictionary(
            dimension => dimension, _ => new List<int>(), StringComparer.Ordinal);

        foreach (var answer in answers)
        {
            if (!totals.TryGetValue(answer.Dimension, out var values))
            {
                throw new ScoringException($"'{answer.Dimension}' is not a known risk dimension.");
            }

            if (answer.Value < AnswerScaleMin || answer.Value > AnswerScaleMax)
            {
                throw new ScoringException(
                    $"The answer {answer.Value} for '{answer.Dimension}' is outside the "
                    + $"{AnswerScaleMin}..{AnswerScaleMax} scale this method scores.");
            }

            values.Add(answer.Value);
        }

        // Unanswered dimensions are excluded and the remaining weights are
        // renormalised, so skipping a section neither inflates nor deflates the score.
        var answeredWeight = DimensionWeights
            .Where(pair => totals[pair.Key].Count > 0)
            .Sum(pair => pair.Value);

        var breakdown = new Dictionary<string, RiskScoreDimension>(StringComparer.Ordinal);
        var total = 0m;

        foreach (var (dimension, weight) in DimensionWeights)
        {
            var values = totals[dimension];
            var maxScore = values.Count * AnswerScaleMax;

            decimal? ratio = maxScore > 0 ? (decimal)values.Sum() / maxScore : null;
            var effectiveWeight = values.Count > 0 && answeredWeight > 0 ? weight / answeredWeight : 0m;
            var contribution = (ratio ?? 0m) * effectiveWeight * ScoreMax;

            total += contribution;

            breakdown[dimension] = new RiskScoreDimension(
                answered: values.Count,
                rawScore: values.Sum(),
                maxScore: maxScore,
                ratio: ratio.HasValue ? (double)Math.Round(ratio.Value, 4) : null,
                configuredWeight: (double)weight,
                effectiveWeight: (double)Math.Round(effectiveWeight, 4),
                contribution: (double)Math.Round(contribution, 2));
        }

        var score = Math.Clamp(RoundHalfUp(total), ScoreMin, ScoreMax);

        return new RiskScoreResult(score, LevelFor(score), breakdown);
    }

    public static string LevelFor(int score)
    {
        foreach (var (threshold, level) in LevelThresholds)
        {
            if (score >= threshold)
            {
                return level;
            }
        }

        throw new ScoringException($"No level is configured for a score of {score}.");
    }

    private static int RoundHalfUp(decimal value) =>
        (int)Math.Round(value, 0, MidpointRounding.AwayFromZero);
}

public sealed class ScoringException(string message) : Exception(message);
