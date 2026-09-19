"""WardlineAI's trained-risk-predictor taxonomy, and the feature engineering
shared by training and inference.

Kept dependency-free on purpose, the same principle as app/emotion_labels.py:
training/train_risk_predictor.py (needs scikit-learn and joblib),
app/risk_predictor.py (needs joblib to load the trained artifact) and this
project's tests all import this module, and none of them should be forced to
install scikit-learn just to compute a rolling average. The pure feature
function below is also what keeps training and inference from ever quietly
computing a feature two different ways: both call ``build_features``, never
their own copy of the arithmetic.
"""

from pathlib import Path
from statistics import mean
from typing import Final

from app.emotion_labels import EMOTION_TAGS

# ---------------------------------------------------------------------------
# The taxonomy this predictor scores against
# ---------------------------------------------------------------------------

# Ordered low to high — training/train_risk_predictor.py and app/risk_predictor.py
# both check the artifact's saved label order against this tuple exactly, so
# the meaning of "class 0" can never silently drift between a training run
# and the process serving it.
RISK_CATEGORIES: Final[tuple[str, ...]] = ("stable", "elevated_risk", "high_risk")

STATUS_OK: Final[str] = "ok"
STATUS_NOT_ENOUGH_DATA: Final[str] = "not_enough_data"

# ---------------------------------------------------------------------------
# Where the trained artifact lives by default
# ---------------------------------------------------------------------------

DEFAULT_MODEL_PATH: Final[Path] = (
    Path(__file__).resolve().parent.parent / "models" / "risk_predictor.joblib"
)

# ---------------------------------------------------------------------------
# How much diary is enough
# ---------------------------------------------------------------------------

# Fewer diary days than this and no feature below means anything — a trend
# slope over three days is noise, not a pattern. Mirrors
# risk_prediction_config.MINIMUM_DIARY_ENTRIES's two-week bar for the same
# reason a forecast is a stronger claim than an observation — but is its own
# constant rather than an import from there: the two features happen to look
# at some of the same rows today and are free to diverge tomorrow.
MINIMUM_DIARY_DAYS: Final[int] = 14

# The most diary days one assessment reads, for the same reason
# risk_prediction_config caps the rule-based predictor's window: a very long
# history sent by mistake should not turn one request into unbounded work,
# and what someone is like now matters more than what they were like months
# ago.
MAXIMUM_DIARY_DAYS: Final[int] = 200

# ---------------------------------------------------------------------------
# Emotion tags that count as "negative" for the deterioration signal below
# ---------------------------------------------------------------------------

# Every tag in the fixed taxonomy except the two that read as neutral-or-better.
# crisis-risk is included on purpose: it is the single worst tag in the
# taxonomy and must weigh at least as heavily toward "negative" as the others,
# never less.
NEGATIVE_EMOTION_TAGS: Final[tuple[str, ...]] = tuple(
    tag for tag in EMOTION_TAGS if tag not in ("neutral", "hopeful")
)

# ---------------------------------------------------------------------------
# The feature set — small and explainable on purpose (see
# training/train_risk_predictor.py's docstring)
# ---------------------------------------------------------------------------

FEATURE_NAMES: Final[tuple[str, ...]] = (
    "mean_craving",
    "craving_trend",
    "mean_mood",
    "mood_trend",
    "used_today_ratio",
    "negative_emotion_ratio",
    "completion_rate",
    "completion_trend",
)


def _slope(values: list[float]) -> float:
    """Least-squares slope of ``values`` against its own index — points per
    day, on whichever scale ``values`` is in. Zero for fewer than two points;
    the caller's MINIMUM_DIARY_DAYS gate keeps that case from ever reaching
    training or inference for the diary-derived slopes, and the shorter chat/
    task lists are guarded the same way below.
    """
    n = len(values)

    if n < 2:
        return 0.0

    xs = list(range(n))
    x_mean = mean(xs)
    y_mean = mean(values)

    numerator = sum((x - x_mean) * (y - y_mean) for x, y in zip(xs, values, strict=False))
    denominator = sum((x - x_mean) ** 2 for x in xs)

    return numerator / denominator if denominator else 0.0


def build_features(
    craving: list[int],
    mood: list[int],
    used_today: list[bool],
    emotion_tags: list[str],
    completed: list[bool],
) -> dict[str, float]:
    """The eight numbers a day-by-day history reduces to before the trained
    pipeline ever sees it.

    ``craving``, ``mood`` and ``used_today`` come from the diary and are
    assumed non-empty and equal length — the caller's MINIMUM_DIARY_DAYS gate
    guarantees this (see app/risk_predictor.RiskPredictor.assess). ``emotion_tags``
    and ``completed`` come from chat and the task plan respectively and may be
    shorter or empty — a person who never opens chat, or has no active plan
    yet, still gets an assessment built on the diary alone, with the two
    missing signals read as neutral (no deterioration, an even-odds
    completion rate) rather than refused.
    """
    negative_ratio = (
        sum(1 for tag in emotion_tags if tag in NEGATIVE_EMOTION_TAGS) / len(emotion_tags)
        if emotion_tags
        else 0.0
    )
    completion_rate = sum(1 for done in completed if done) / len(completed) if completed else 0.5
    completion_trend = (
        _slope([1.0 if done else 0.0 for done in completed]) if len(completed) >= 2 else 0.0
    )

    return {
        "mean_craving": mean(craving),
        "craving_trend": _slope([float(value) for value in craving]),
        "mean_mood": mean(mood),
        "mood_trend": _slope([float(value) for value in mood]),
        "used_today_ratio": sum(1 for used in used_today if used) / len(used_today),
        "negative_emotion_ratio": negative_ratio,
        "completion_rate": completion_rate,
        "completion_trend": completion_trend,
    }


def feature_vector(features: dict[str, float]) -> list[float]:
    """``features`` (as ``build_features`` returns it) in the fixed column
    order the trained pipeline expects — one place this ordering is decided,
    so training and inference can never silently disagree on which column is
    which."""
    return [features[name] for name in FEATURE_NAMES]
