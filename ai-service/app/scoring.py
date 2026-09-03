"""Deterministic, rule-based risk scoring.

Not an LLM call. The same answers always produce the same score, and the
breakdown shows exactly how that score was reached: every dimension's raw total,
what it was out of, the weight applied to it, and the points it contributed.
The plan generator and any clinical review read that breakdown, so it is part of
the contract rather than debugging output.

The method, in full:

1. Answers are grouped by the dimension each one carries.
2. Each dimension gets a ratio: its answers' total over the worst its answers
   could have been. One dimension asked twice and another asked five times are
   therefore comparable, and adding a question to the bank does not inflate the
   dimension it belongs to.
3. Each ratio is multiplied by that dimension's weight and the results summed.
   Weights are renormalised over the dimensions actually answered, so a
   questionnaire missing a dimension scores the answers it has rather than
   counting the silence as "no risk".
4. The total is a fraction of 1.0, reported as 0..100 and rounded half up.
5. The level is the highest band the score reaches.

Every number involved is in ``scoring_config``; there are none here.
"""

from dataclasses import dataclass
from decimal import ROUND_HALF_UP, Decimal

from app import scoring_config as config


class ScoringError(ValueError):
    """An answer set that cannot be scored, as opposed to one that scores low."""


@dataclass(frozen=True)
class DimensionBreakdown:
    """Why one dimension contributed what it did."""

    answered: int
    raw_score: int
    max_score: int
    # raw_score / max_score, 0.0..1.0. None when the dimension was not asked:
    # unanswered is not the same as answered-with-zero, and reporting 0.0 here
    # would read as "measured, and fine".
    ratio: float | None
    configured_weight: float
    # The weight actually applied, after renormalising over answered
    # dimensions. Equals configured_weight when every dimension was answered.
    effective_weight: float
    # Points this dimension put on the 0..100 score, before rounding.
    contribution: float

    def as_dict(self) -> dict[str, float | int | None]:
        return {
            "answered": self.answered,
            "rawScore": self.raw_score,
            "maxScore": self.max_score,
            "ratio": _round(self.ratio, 4) if self.ratio is not None else None,
            "configuredWeight": self.configured_weight,
            "effectiveWeight": _round(self.effective_weight, 4),
            "contribution": _round(self.contribution, 2),
        }


@dataclass(frozen=True)
class RiskScore:
    score: int
    level: str
    breakdown: dict[str, DimensionBreakdown]

    def as_dict(self) -> dict[str, object]:
        return {
            "score": self.score,
            "level": self.level,
            "breakdown": {
                dimension: detail.as_dict() for dimension, detail in self.breakdown.items()
            },
        }


@dataclass(frozen=True)
class Answer:
    """One answer as the backend stores and forwards it."""

    dimension: str
    value: int


def score_answers(answers: list[Answer]) -> RiskScore:
    """Score a completed questionnaire.

    Raises ScoringError for an answer set that is not scoreable at all — no
    answers, an unknown dimension, or a value outside the configured scale.
    Guessing at any of those would produce a plausible-looking score that means
    nothing, which is worse than a failure the backend can report.
    """
    if not answers:
        raise ScoringError("No answers were supplied.")

    totals: dict[str, list[int]] = {dimension: [] for dimension in config.DIMENSION_WEIGHTS}

    for answer in answers:
        if answer.dimension not in config.DIMENSION_WEIGHTS:
            raise ScoringError(f"'{answer.dimension}' is not a known risk dimension.")

        if not config.ANSWER_SCALE_MIN <= answer.value <= config.ANSWER_SCALE_MAX:
            raise ScoringError(
                f"The answer {answer.value} for '{answer.dimension}' is outside the "
                f"{config.ANSWER_SCALE_MIN}..{config.ANSWER_SCALE_MAX} scale this method scores."
            )

        totals[answer.dimension].append(answer.value)

    # Renormalising over the dimensions actually answered. Without it, a missing
    # dimension would quietly hold its weight at a ratio of zero and drag every
    # score down — reporting less risk than was measured.
    answered_weight = sum(
        weight for dimension, weight in config.DIMENSION_WEIGHTS.items() if totals[dimension]
    )

    breakdown: dict[str, DimensionBreakdown] = {}
    total = 0.0

    for dimension, weight in config.DIMENSION_WEIGHTS.items():
        values = totals[dimension]
        max_score = len(values) * config.ANSWER_SCALE_MAX

        # A dimension whose questions all offer a maximum of zero cannot
        # discriminate; treating it as a full-marks ratio would be a divide by
        # zero dressed up as risk.
        ratio = (sum(values) / max_score) if max_score > 0 else None
        effective_weight = (weight / answered_weight) if values and answered_weight > 0 else 0.0
        contribution = (ratio or 0.0) * effective_weight * config.SCORE_MAX

        total += contribution
        breakdown[dimension] = DimensionBreakdown(
            answered=len(values),
            raw_score=sum(values),
            max_score=max_score,
            ratio=ratio,
            configured_weight=weight,
            effective_weight=effective_weight,
            contribution=contribution,
        )

    score = _round_half_up(total)

    # Rounding cannot push a score out of the reportable range, but clamping
    # keeps that a fact about the code rather than about the current weights.
    score = max(config.SCORE_MIN, min(config.SCORE_MAX, score))

    return RiskScore(score=score, level=level_for(score), breakdown=breakdown)


def level_for(score: int) -> str:
    """The highest band the score reaches."""
    for threshold, level in config.LEVEL_THRESHOLDS:
        if score >= threshold:
            return level

    # Unreachable while the last threshold is SCORE_MIN, which a test pins.
    raise ScoringError(f"No level is configured for a score of {score}.")


def _round_half_up(value: float) -> int:
    """Half-up rounding, so 0.5 is not a coin flip.

    Python's built-in round() is banker's rounding: round(2.5) is 2 and
    round(3.5) is 4. For a score somebody may have to justify, "rounds up at
    the half" is the rule that can be explained.
    """
    return int(Decimal(str(value)).quantize(Decimal("1"), rounding=ROUND_HALF_UP))


def _round(value: float, places: int) -> float:
    quantum = Decimal(1).scaleb(-places)
    return float(Decimal(str(value)).quantize(quantum, rounding=ROUND_HALF_UP))
