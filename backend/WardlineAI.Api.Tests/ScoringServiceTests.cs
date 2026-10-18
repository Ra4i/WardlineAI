using WardlineAI.Api.Services.RiskAssessment;

namespace WardlineAI.Api.Tests;

public class ScoringServiceTests
{
    private static readonly IReadOnlyList<string> AllDimensions = [.. ScoringService.DimensionWeights.Keys];

    private readonly ScoringService _scoring = new();

    private static List<StoredAnswer> AnswersAt(
        int value, IReadOnlyList<string>? dimensions = null, int perDimension = 2) =>
        [
            .. (dimensions ?? AllDimensions)
                .SelectMany(dimension => Enumerable.Range(0, perDimension)
                    .Select(_ => new StoredAnswer(Guid.NewGuid().ToString(), dimension, value, "answer"))),
        ];

    [Fact]
    public void The_best_possible_answers_score_zero_and_read_low()
    {
        var result = _scoring.Score(AnswersAt(ScoringService.AnswerScaleMin));

        Assert.Equal(ScoringService.ScoreMin, result.Score);
        Assert.Equal(RiskLevels.Low, result.Level);
    }

    [Fact]
    public void The_worst_possible_answers_score_full_marks_and_read_high()
    {
        var result = _scoring.Score(AnswersAt(ScoringService.AnswerScaleMax));

        Assert.Equal(ScoringService.ScoreMax, result.Score);
        Assert.Equal(RiskLevels.High, result.Level);
    }

    [Fact]
    public void Answers_one_step_above_the_floor_read_moderate()
    {
        var result = _scoring.Score(AnswersAt(1));

        Assert.Equal(RiskLevels.Moderate, result.Level);
        Assert.True(result.Score is > 0 and < 100);
    }

    [Fact]
    public void Answers_one_step_below_the_ceiling_read_high() =>
        Assert.Equal(RiskLevels.High, _scoring.Score(AnswersAt(2)).Level);

    [Fact]
    public void The_three_levels_are_ordered_by_how_concerning_the_answers_are()
    {
        var scores = Enumerable.Range(0, 4).Select(value => _scoring.Score(AnswersAt(value)).Score).ToList();

        Assert.Equal(scores.OrderBy(score => score), scores);
        Assert.Equal(scores.Count, scores.Distinct().Count());
    }

    [Fact]
    public void The_same_answers_always_score_the_same()
    {
        var answers = AnswersAt(2);
        var once = _scoring.Score(answers).Score;

        Assert.All(Enumerable.Range(0, 5), _ => Assert.Equal(once, _scoring.Score(answers).Score));
    }

    [Fact]
    public void The_order_answers_arrive_in_does_not_change_the_score()
    {
        var answers = new List<StoredAnswer>
        {
            new("q1", RiskDimensions.SubstanceUseFrequency, 3, "label"),
            new("q2", RiskDimensions.MentalState, 1, "label"),
            new("q3", RiskDimensions.DepressiveSymptoms, 2, "label"),
            new("q4", RiskDimensions.FamilyEnvironment, 0, "label"),
            new("q5", RiskDimensions.SchoolProblems, 1, "label"),
            new("q6", RiskDimensions.SocialContacts, 2, "label"),
        };

        Assert.Equal(
            _scoring.Score(answers).Score,
            _scoring.Score([.. answers.AsEnumerable().Reverse()]).Score);
    }

    [Fact]
    public void The_breakdown_explains_every_dimension()
    {
        var result = _scoring.Score(AnswersAt(2));

        Assert.Equal(AllDimensions.OrderBy(d => d), result.Breakdown!.Keys.OrderBy(d => d));

        foreach (var (dimension, detail) in result.Breakdown!)
        {
            Assert.Equal(2, detail.Answered);
            Assert.Equal(4, detail.RawScore);
            Assert.Equal(2 * ScoringService.AnswerScaleMax, detail.MaxScore);
            Assert.Equal(2.0 / 3.0, detail.Ratio!.Value, precision: 4);
            Assert.Equal((double)ScoringService.DimensionWeights[dimension], detail.ConfiguredWeight);
        }
    }

    [Fact]
    public void The_contributions_add_up_to_the_score()
    {
        var result = _scoring.Score(AnswersAt(2));
        var total = result.Breakdown!.Values.Sum(detail => detail.Contribution);

        Assert.True(Math.Abs(total - result.Score) <= 0.5);
    }

    [Fact]
    public void The_documented_weights_form_a_whole() =>
        Assert.Equal(1.0m, ScoringService.DimensionWeights.Values.Sum());

    [Fact]
    public void Every_spec_dimension_is_weighted() =>
        Assert.Equal(
            new HashSet<string>(RiskDimensions.All, StringComparer.Ordinal),
            new HashSet<string>(ScoringService.DimensionWeights.Keys, StringComparer.Ordinal));

    [Fact]
    public void Frequency_of_use_moves_the_score_more_than_any_context_dimension()
    {
        string[] context =
        [
            RiskDimensions.FamilyEnvironment, RiskDimensions.SchoolProblems, RiskDimensions.SocialContacts,
        ];

        int ScoreWithOnly(string dimension)
        {
            var answers = AnswersAt(0);
            answers.Add(new StoredAnswer("extra", dimension, ScoringService.AnswerScaleMax, "label"));

            return _scoring.Score(answers).Score;
        }

        var use = ScoreWithOnly(RiskDimensions.SubstanceUseFrequency);

        Assert.All(context, dimension => Assert.True(use > ScoreWithOnly(dimension)));
    }

    [Fact]
    public void A_worse_answer_never_lowers_the_score()
    {
        var baseline = _scoring.Score(AnswersAt(1)).Score;

        foreach (var dimension in AllDimensions)
        {
            var worsened = AnswersAt(1);
            var index = worsened.FindIndex(answer => answer.Dimension == dimension && answer.Value == 1);
            worsened[index] = worsened[index] with { Value = 3 };

            Assert.True(_scoring.Score(worsened).Score >= baseline);
        }
    }

    [Fact]
    public void An_unasked_dimension_is_not_counted_as_no_risk()
    {
        string[] asked = [RiskDimensions.SubstanceUseFrequency, RiskDimensions.DepressiveSymptoms];

        var partial = _scoring.Score(AnswersAt(ScoringService.AnswerScaleMax, asked));

        Assert.Equal(ScoringService.ScoreMax, partial.Score);
        Assert.Equal(RiskLevels.High, partial.Level);
    }

    [Fact]
    public void An_unasked_dimension_reports_no_ratio_rather_than_zero()
    {
        var result = _scoring.Score(AnswersAt(1, [RiskDimensions.SubstanceUseFrequency]));

        var asked = result.Breakdown![RiskDimensions.SubstanceUseFrequency];
        var unasked = result.Breakdown![RiskDimensions.SchoolProblems];

        Assert.NotNull(asked.Ratio);
        Assert.Equal(1.0, asked.EffectiveWeight, precision: 6);

        Assert.Null(unasked.Ratio);
        Assert.Equal(0, unasked.Answered);
        Assert.Equal(0.0, unasked.EffectiveWeight);
    }

    [Fact]
    public void Asking_a_dimension_more_often_does_not_inflate_it()
    {
        var twice = _scoring.Score(AnswersAt(2, perDimension: 2)).Score;
        var fiveTimes = _scoring.Score(AnswersAt(2, perDimension: 5)).Score;

        Assert.Equal(twice, fiveTimes);
    }

    [Fact]
    public void No_answers_is_an_error_rather_than_a_score_of_zero()
    {
        var error = Assert.Throws<ScoringException>(() => _scoring.Score([]));

        Assert.Contains("No answers", error.Message, StringComparison.Ordinal);
    }

    // Stored assessments keep the question ids of their day, so an old one can
    // answer a question that has since been removed. Scoring reads only the
    // dimension and the value: such an answer neither fails nor shifts the score.
    [Fact]
    public void A_question_id_no_longer_in_the_questionnaire_neither_fails_nor_changes_the_score()
    {
        var current = AnswersAt(2);
        var removed = current.Select(answer => answer with { QuestionId = Guid.NewGuid().ToString() }).ToList();

        Assert.Equal(_scoring.Score(current).Score, _scoring.Score(removed).Score);
    }

    [Fact]
    public void An_unknown_dimension_is_refused()
    {
        var error = Assert.Throws<ScoringException>(
            () => _scoring.Score([new StoredAnswer("q1", "astrology", 1, "label")]));

        Assert.Contains("not a known risk dimension", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(ScoringService.AnswerScaleMax + 1)]
    [InlineData(99)]
    public void An_answer_outside_the_scale_is_refused_rather_than_mis_scored(int value)
    {
        var error = Assert.Throws<ScoringException>(
            () => _scoring.Score([new StoredAnswer("q1", RiskDimensions.MentalState, value, "label")]));

        Assert.Contains("outside the", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_score_in_the_range_has_a_level() =>
        Assert.All(
            Enumerable.Range(ScoringService.ScoreMin, ScoringService.ScoreMax - ScoringService.ScoreMin + 1),
            score => Assert.Contains(ScoringService.LevelFor(score), RiskLevels.Scored));

    [Fact]
    public void The_bands_are_ordered_and_cover_the_floor()
    {
        var thresholds = ScoringService.LevelThresholds.Select(pair => pair.Threshold).ToList();

        Assert.Equal(thresholds.OrderByDescending(t => t), thresholds);
        Assert.Equal(ScoringService.ScoreMin, thresholds[^1]);
    }

    [Theory]
    [InlineData(0, RiskLevels.Low)]
    [InlineData(29, RiskLevels.Low)]
    [InlineData(30, RiskLevels.Moderate)]
    [InlineData(59, RiskLevels.Moderate)]
    [InlineData(60, RiskLevels.High)]
    [InlineData(100, RiskLevels.High)]
    public void The_documented_boundaries_hold(int score, string expected) =>
        Assert.Equal(expected, ScoringService.LevelFor(score));

    [Fact]
    public void A_level_never_goes_down_as_the_score_goes_up()
    {
        var levels = RiskLevels.Scored.ToList();

        var seen = Enumerable
            .Range(ScoringService.ScoreMin, ScoringService.ScoreMax - ScoringService.ScoreMin + 1)
            .Select(score => levels.IndexOf(ScoringService.LevelFor(score)))
            .ToList();

        Assert.Equal(seen.OrderBy(index => index), seen);
    }
}
