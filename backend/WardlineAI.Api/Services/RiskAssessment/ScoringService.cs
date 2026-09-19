namespace WardlineAI.Api.Services.RiskAssessment;

// Deterministic, rule-based risk scoring.
//
// Ported exactly from the Python AI service's former app/scoring.py and
// app/scoring_config.py (TASK-011). It moved here because it was never AI:
// the same answers always produce the same score by fixed weights and
// arithmetic a clinician can read, which is business logic this backend
// owns directly rather than a round trip to a service built for inference.
// The Python side keeps only the shared vocabulary it still needs for plan
// generation — see ai-service/app/risk_taxonomy.py.
//
// The method, in full:
//
// 1. Answers are grouped by the dimension each one carries.
// 2. Each dimension gets a ratio: its answers' total over the worst its
//    answers could have been. One dimension asked twice and another asked
//    five times are therefore comparable, and adding a question to the bank
//    does not inflate the dimension it belongs to.
// 3. Each ratio is multiplied by that dimension's weight and the results
//    summed. Weights are renormalised over the dimensions actually
//    answered, so a questionnaire missing a dimension scores the answers it
//    has rather than counting the silence as "no risk".
// 4. The total is a fraction of 1.0, reported as 0..100 and rounded half up.
// 5. The level is the highest band the score reaches.
//
// Every number the method uses is declared below; nothing past this comment
// block is a magic number.
public sealed class ScoringService
{
    // ---------------------------------------------------------------------
    // The answer scale
    // ---------------------------------------------------------------------

    // Every question in the bank offers options valued 0..3, ordered from
    // least to most concerning, and RiskAssessmentController validates a
    // submitted value against the options it actually offered before this
    // is ever called.
    //
    // This is the one coupling between the bank and the scorer: a question
    // added with a wider scale must be reflected here, or its answers would
    // be scored against the wrong maximum. Rather than let that pass
    // silently, an answer outside the range is rejected.
    public const int AnswerScaleMin = 0;
    public const int AnswerScaleMax = 3;

    // ---------------------------------------------------------------------
    // The six dimensions and what each is worth
    // ---------------------------------------------------------------------

    // How much each dimension contributes to the overall score, as a share
    // of 1.0.
    //
    // The reasoning, so it can be argued with rather than guessed at:
    //   - Frequency of use is the heaviest single signal: it is the
    //     behaviour the assessment exists to measure, not a correlate of it.
    //   - Depressive symptoms and mental state come next. They carry the
    //     risk that makes intervention urgent rather than merely advisable,
    //     and they are weighted separately because one describes a
    //     persistent state and the other a current one.
    //   - Family environment, school problems and social contacts are
    //     context. They shape how much support a young person has, but on
    //     their own they describe circumstances rather than harm, so no one
    //     of them can dominate a score.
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

    // ---------------------------------------------------------------------
    // The score and its levels
    // ---------------------------------------------------------------------

    // Scores are reported on 0..100 — a percentage of the worst possible
    // answer set, not a count of points, so the range does not move when
    // the bank grows.
    public const int ScoreMin = 0;
    public const int ScoreMax = 100;

    // The lowest score that earns each level, checked from the top down.
    //
    // The bands are deliberately not equal thirds. A young person answering
    // the second option on most questions lands around 33 and should
    // already read as moderate rather than low: the cost of over-referring
    // here is a conversation, and the cost of under-referring is missing
    // someone.
    public static readonly IReadOnlyList<(int Threshold, string Level)> LevelThresholds =
    [
        (60, RiskLevels.High),
        (30, RiskLevels.Moderate),
        (ScoreMin, RiskLevels.Low),
    ];

    // Raises ScoringException for an answer set that is not scoreable at
    // all — no answers, an unknown dimension, or a value outside the
    // configured scale. Guessing at any of those would produce a
    // plausible-looking score that means nothing, which is worse than a
    // failure the caller can report. In practice RiskAssessmentController
    // validates every answer against the active question bank before this
    // is ever called, so this is a defensive floor rather than a path a
    // real submission is expected to take.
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

        // Renormalising over the dimensions actually answered. Without it, a
        // missing dimension would quietly hold its weight at a ratio of zero
        // and drag every score down — reporting less risk than was measured.
        var answeredWeight = DimensionWeights
            .Where(pair => totals[pair.Key].Count > 0)
            .Sum(pair => pair.Value);

        var breakdown = new Dictionary<string, RiskScoreDimension>(StringComparer.Ordinal);
        var total = 0m;

        foreach (var (dimension, weight) in DimensionWeights)
        {
            var values = totals[dimension];
            var maxScore = values.Count * AnswerScaleMax;

            // A dimension whose questions all offer a maximum of zero cannot
            // discriminate; treating it as a full-marks ratio would be a
            // divide by zero dressed up as risk.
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

    // The highest band the score reaches.
    public static string LevelFor(int score)
    {
        foreach (var (threshold, level) in LevelThresholds)
        {
            if (score >= threshold)
            {
                return level;
            }
        }

        // Unreachable while the last threshold is ScoreMin, which
        // ScoringServiceTests pins.
        throw new ScoringException($"No level is configured for a score of {score}.");
    }

    // Half-up rounding, so 0.5 is not a coin flip: the default midpoint rule
    // (ToEven, "banker's rounding") would round 2.5 to 2 and 3.5 to 4. For a
    // score somebody may have to justify, "rounds up at the half" is the rule
    // that can be explained. decimal throughout the computation above, rather
    // than double, is what makes this rounding exact at the boundaries the
    // level thresholds check — no binary floating-point surprises at exactly
    // 30.0 or 60.0.
    private static int RoundHalfUp(decimal value) =>
        (int)Math.Round(value, 0, MidpointRounding.AwayFromZero);
}

public sealed class ScoringException(string message) : Exception(message);
