"""The scoring method itself, tested as a pure function.

These assert behaviour a clinician could argue with — that more use scores
higher, that the weights are the ones documented, that a missing dimension is
not read as safety — rather than pinning arbitrary numbers.
"""

import pytest

from app import scoring_config as config
from app.scoring import Answer, ScoringError, level_for, score_answers

ALL_DIMENSIONS = tuple(config.DIMENSION_WEIGHTS)


def answers_at(value: int, dimensions=ALL_DIMENSIONS, per_dimension: int = 2) -> list[Answer]:
    """A complete questionnaire answered the same way throughout."""
    return [Answer(dimension=d, value=value) for d in dimensions for _ in range(per_dimension)]


# ---------------------------------------------------------------------------
# The three levels
# ---------------------------------------------------------------------------


def test_the_best_possible_answers_score_zero_and_read_low():
    result = score_answers(answers_at(config.ANSWER_SCALE_MIN))

    assert result.score == config.SCORE_MIN
    assert result.level == config.LEVEL_LOW


def test_the_worst_possible_answers_score_full_marks_and_read_high():
    result = score_answers(answers_at(config.ANSWER_SCALE_MAX))

    assert result.score == config.SCORE_MAX
    assert result.level == config.LEVEL_HIGH


def test_answers_one_step_above_the_floor_read_moderate():
    result = score_answers(answers_at(1))

    assert result.level == config.LEVEL_MODERATE
    assert config.SCORE_MIN < result.score < config.SCORE_MAX


def test_answers_one_step_below_the_ceiling_read_high():
    assert score_answers(answers_at(2)).level == config.LEVEL_HIGH


def test_the_three_levels_are_ordered_by_how_concerning_the_answers_are():
    scores = [score_answers(answers_at(v)).score for v in range(4)]

    assert scores == sorted(scores)
    assert len(set(scores)) == len(scores)


# ---------------------------------------------------------------------------
# Determinism and explainability
# ---------------------------------------------------------------------------


def test_the_same_answers_always_score_the_same():
    answers = answers_at(2)
    once = score_answers(answers).score

    assert [score_answers(answers).score for _ in range(5)] == [once] * 5


def test_the_order_answers_arrive_in_does_not_change_the_score():
    answers = [
        Answer(config.SUBSTANCE_USE_FREQUENCY, 3),
        Answer(config.MENTAL_STATE, 1),
        Answer(config.DEPRESSIVE_SYMPTOMS, 2),
        Answer(config.FAMILY_ENVIRONMENT, 0),
        Answer(config.SCHOOL_PROBLEMS, 1),
        Answer(config.SOCIAL_CONTACTS, 2),
    ]

    assert score_answers(answers).score == score_answers(list(reversed(answers))).score


def test_the_breakdown_explains_every_dimension():
    result = score_answers(answers_at(2))

    assert set(result.breakdown) == set(config.DIMENSION_WEIGHTS)

    for dimension, detail in result.breakdown.items():
        assert detail.answered == 2
        assert detail.raw_score == 4
        assert detail.max_score == 2 * config.ANSWER_SCALE_MAX
        assert detail.ratio == pytest.approx(2 / 3)
        assert detail.configured_weight == config.DIMENSION_WEIGHTS[dimension]


def test_the_contributions_add_up_to_the_score():
    result = score_answers(answers_at(2))
    total = sum(detail.contribution for detail in result.breakdown.values())

    # Equal to the reported score up to the documented half-up rounding.
    assert abs(total - result.score) <= 0.5


# ---------------------------------------------------------------------------
# The weights
# ---------------------------------------------------------------------------


def test_the_documented_weights_form_a_whole():
    assert sum(config.DIMENSION_WEIGHTS.values()) == pytest.approx(1.0)


def test_every_spec_dimension_is_weighted():
    assert set(config.DIMENSION_WEIGHTS) == {
        config.SUBSTANCE_USE_FREQUENCY,
        config.MENTAL_STATE,
        config.FAMILY_ENVIRONMENT,
        config.SCHOOL_PROBLEMS,
        config.SOCIAL_CONTACTS,
        config.DEPRESSIVE_SYMPTOMS,
    }


def test_frequency_of_use_moves_the_score_more_than_any_context_dimension():
    """The heaviest dimension is the behaviour being measured, not a correlate."""
    context = (config.FAMILY_ENVIRONMENT, config.SCHOOL_PROBLEMS, config.SOCIAL_CONTACTS)

    def score_with_only(dimension: str) -> int:
        answers = answers_at(0)
        answers.append(Answer(dimension=dimension, value=config.ANSWER_SCALE_MAX))
        return score_answers(answers).score

    use = score_with_only(config.SUBSTANCE_USE_FREQUENCY)

    assert all(use > score_with_only(dimension) for dimension in context)


def test_a_worse_answer_never_lowers_the_score():
    baseline = score_answers(answers_at(1)).score

    for dimension in ALL_DIMENSIONS:
        worsened = answers_at(1)
        worsened[worsened.index(Answer(dimension=dimension, value=1))] = Answer(dimension, 3)

        assert score_answers(worsened).score >= baseline


# ---------------------------------------------------------------------------
# A questionnaire that does not cover every dimension
# ---------------------------------------------------------------------------


def test_an_unasked_dimension_is_not_counted_as_no_risk():
    """The bank is editable, so a dimension can go missing. Silence is not safety."""
    asked = [config.SUBSTANCE_USE_FREQUENCY, config.DEPRESSIVE_SYMPTOMS]

    partial = score_answers(answers_at(config.ANSWER_SCALE_MAX, dimensions=asked))

    # Every dimension answered at its worst, so the score is full marks even
    # though four dimensions were never put to the user.
    assert partial.score == config.SCORE_MAX
    assert partial.level == config.LEVEL_HIGH


def test_an_unasked_dimension_reports_no_ratio_rather_than_zero():
    result = score_answers(answers_at(1, dimensions=[config.SUBSTANCE_USE_FREQUENCY]))

    asked = result.breakdown[config.SUBSTANCE_USE_FREQUENCY]
    unasked = result.breakdown[config.SCHOOL_PROBLEMS]

    assert asked.ratio is not None
    assert asked.effective_weight == pytest.approx(1.0)

    # Distinguishable from a dimension answered "never", which has ratio 0.0.
    assert unasked.ratio is None
    assert unasked.answered == 0
    assert unasked.effective_weight == 0.0


def test_asking_a_dimension_more_often_does_not_inflate_it():
    """Adding questions to the bank must not shift what a score means."""
    twice = score_answers(answers_at(2, per_dimension=2)).score
    five_times = score_answers(answers_at(2, per_dimension=5)).score

    assert twice == five_times


# ---------------------------------------------------------------------------
# Answer sets that cannot be scored
# ---------------------------------------------------------------------------


def test_no_answers_is_an_error_rather_than_a_score_of_zero():
    with pytest.raises(ScoringError, match="No answers"):
        score_answers([])


def test_an_unknown_dimension_is_refused():
    with pytest.raises(ScoringError, match="not a known risk dimension"):
        score_answers([Answer(dimension="astrology", value=1)])


@pytest.mark.parametrize("value", [-1, config.ANSWER_SCALE_MAX + 1, 99])
def test_an_answer_outside_the_scale_is_refused_rather_than_mis_scored(value):
    with pytest.raises(ScoringError, match="outside the"):
        score_answers([Answer(dimension=config.MENTAL_STATE, value=value)])


# ---------------------------------------------------------------------------
# The level bands
# ---------------------------------------------------------------------------


def test_every_score_in_the_range_has_a_level():
    assert all(
        level_for(score) in config.LEVELS
        for score in range(config.SCORE_MIN, config.SCORE_MAX + 1)
    )


def test_the_bands_are_ordered_and_cover_the_floor():
    thresholds = [threshold for threshold, _ in config.LEVEL_THRESHOLDS]

    assert thresholds == sorted(thresholds, reverse=True)
    assert thresholds[-1] == config.SCORE_MIN


@pytest.mark.parametrize(
    ("score", "expected"),
    [
        (0, config.LEVEL_LOW),
        (29, config.LEVEL_LOW),
        (30, config.LEVEL_MODERATE),
        (59, config.LEVEL_MODERATE),
        (60, config.LEVEL_HIGH),
        (100, config.LEVEL_HIGH),
    ],
)
def test_the_documented_boundaries_hold(score, expected):
    assert level_for(score) == expected


def test_a_level_never_goes_down_as_the_score_goes_up():
    seen = [
        config.LEVELS.index(level_for(s))
        for s in range(config.SCORE_MIN, config.SCORE_MAX + 1)
    ]

    assert seen == sorted(seen)
