"""Synthetic training data for the risk-prediction model — simulated user
histories (diary mood/craving/used-today, a chat emotion tag, and a planned
task's completion, one of each per day over a multi-week window), each
reduced to a risk category by a documented, deliberately simple labeling
heuristic.

---------------------------------------------------------------------------
This heuristic IS the ground truth — read this before trusting a metric
---------------------------------------------------------------------------

There is no clinical outcome data behind any label this file produces: no
relapse record, no clinician assessment, nothing a real person ever lived
through. Every label comes from the rule stated in full below — rising
craving, more negative emotion late in the window, and a falling
task-completion rate read as elevated or high risk; the absence of all three
reads as stable. This is a deliberate simplification standing in for real
outcome labels until WardlineAI has consented, anonymized data to train on
instead. See ai-service/README.md's Model Limitations section.
training/train_risk_predictor.py trains a model to approximate this rule from
a handful of engineered features — the trained model can be no more correct
than this heuristic is, only faster and more consistent at applying it.

---------------------------------------------------------------------------
How one synthetic history is built
---------------------------------------------------------------------------

Each simulated user gets a hidden "trajectory": a starting craving and mood
level, and independent per-day drift rates for craving, negative-emotion
probability and task-completion probability, all sampled from wide,
overlapping ranges — so no two users look alike and no single feature
cleanly separates the classes on its own. WINDOW_DAYS of daily readings are
then sampled day by day from that trajectory with random noise layered on
top: exactly one diary entry, one chat emotion tag and one task outcome per
day. A real user's history is rarely this complete — see MISSING SIGNALS
below — but training data with every day filled in keeps the labeling
heuristic's first-half/second-half comparison meaningful without also having
to simulate gaps.

The label is then computed by ``label_history`` purely from the sampled
day-by-day series — never from the hidden drift rates directly — the same
information a real deployment would have. This keeps the label a genuine,
imperfectly learnable function of the visible signals (the heuristic compares
window halves; the trained model's features are rolling averages and
whole-window trend slopes — related but not identical arithmetic) rather than
a guaranteed leak of the generator's own internal state.

MISSING SIGNALS: real histories will have gaps (no chat that week, no active
plan yet). app/risk_predictor_labels.build_features handles that by reading a
missing signal as neutral; this generator's every-day-filled histories are
why that path is exercised by the endpoint tests, not by training.
"""

import random
from collections import Counter
from dataclasses import dataclass
from statistics import mean
from typing import Final

from app.risk_predictor_labels import NEGATIVE_EMOTION_TAGS, RISK_CATEGORIES

WINDOW_DAYS: Final[int] = 21
N_SAMPLES_DEFAULT: Final[int] = 3000

POSITIVE_EMOTION_TAGS: Final[tuple[str, ...]] = ("neutral", "hopeful")

# crisis-risk is drawn far less often than the other negative tags — it is
# the rarest tag in the real taxonomy (see training/dataset.py's own
# curated examples), and a synthetic history where it shows up as often as
# "sad" would not resemble what this model will actually be fed.
_NEGATIVE_TAG_WEIGHTS: Final[dict[str, float]] = {
    tag: (0.5 if tag == "crisis-risk" else 3.0) for tag in NEGATIVE_EMOTION_TAGS
}

# --------------------------------------------------------------------------
# The labeling heuristic — see the module docstring's disclaimer. Every
# constant that decides a label lives here, in one place, the same principle
# app/risk_prediction_config.py holds its own thresholds to.
# --------------------------------------------------------------------------

# How much weight each half-window delta carries in the combined score.
# Craving carries the most because it is the one number every other feature
# here — and the app's separate rule-based /predict-risk — already treats as
# the primary signal; emotion and completion add texture on top of it.
CRAVING_WEIGHT: Final[float] = 0.45
EMOTION_WEIGHT: Final[float] = 0.30
COMPLETION_WEIGHT: Final[float] = 0.25

# Craving runs 0-10; dividing its half-window delta by this puts it on
# roughly the same 0-1 scale as the emotion and completion deltas (each a
# difference of two fractions) before the weights above are applied.
CRAVING_DELTA_SCALE: Final[float] = 5.0

ELEVATED_RISK_THRESHOLD: Final[float] = 0.10
HIGH_RISK_THRESHOLD: Final[float] = 0.24


@dataclass(frozen=True)
class SyntheticHistory:
    craving: list[int]
    mood: list[int]
    used_today: list[bool]
    emotion_tags: list[str]
    completed: list[bool]
    label: str


def _negative_ratio(tags: list[str]) -> float:
    if not tags:
        return 0.0

    return sum(1 for tag in tags if tag in NEGATIVE_EMOTION_TAGS) / len(tags)


def _completion_rate(completed: list[bool]) -> float:
    if not completed:
        return 0.0

    return sum(1 for done in completed if done) / len(completed)


def label_history(
    craving: list[int], mood: list[int], emotion_tags: list[str], completed: list[bool]
) -> str:
    """The ground-truth heuristic — see the module docstring's disclaimer.

    Deliberately reads only the three signals a real deployment would ever
    have (mood is not one of them — see MISSING SIGNALS in the docstring,
    mood informs the model's features but not this label), split into the
    window's first and second half. ``craving`` and ``mood`` must be the same
    length; ``mood`` is accepted for a stable call signature even though this
    function does not read it, so a caller never has to remember which of the
    two lists this particular function skips.
    """
    del mood

    half = len(craving) // 2

    craving_delta = mean(craving[half:]) - mean(craving[:half])

    neg_first = _negative_ratio(emotion_tags[:half])
    neg_second = _negative_ratio(emotion_tags[half:])
    emotion_delta = neg_second - neg_first

    completion_first = _completion_rate(completed[:half])
    completion_second = _completion_rate(completed[half:])
    completion_delta = completion_first - completion_second  # positive = falling

    score = (
        CRAVING_WEIGHT * (craving_delta / CRAVING_DELTA_SCALE)
        + EMOTION_WEIGHT * emotion_delta
        + COMPLETION_WEIGHT * completion_delta
    )

    if score >= HIGH_RISK_THRESHOLD:
        return "high_risk"
    if score >= ELEVATED_RISK_THRESHOLD:
        return "elevated_risk"

    return "stable"


def _clip(value: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, value))


def _sample_emotion_tag(rng: random.Random, negative_probability: float) -> str:
    if rng.random() < negative_probability:
        tags = list(_NEGATIVE_TAG_WEIGHTS)
        weights = list(_NEGATIVE_TAG_WEIGHTS.values())

        return rng.choices(tags, weights=weights, k=1)[0]

    return rng.choice(POSITIVE_EMOTION_TAGS)


def _generate_history(rng: random.Random) -> SyntheticHistory:
    baseline_craving = rng.uniform(1.0, 6.0)
    craving_drift = rng.uniform(-0.15, 0.22)  # craving points per day

    baseline_mood = rng.uniform(4.0, 8.0)

    base_negative_prob = rng.uniform(0.10, 0.55)
    negative_drift = rng.uniform(-0.010, 0.020)  # probability per day

    base_completion_prob = rng.uniform(0.40, 0.90)
    # Positive means the completion probability falls over the window —
    # the intuitive "decline" direction, matching craving_drift's "rising is
    # positive" convention.
    completion_decline = rng.uniform(-0.015, 0.025)

    craving: list[int] = []
    mood: list[int] = []
    used_today: list[bool] = []
    emotion_tags: list[str] = []
    completed: list[bool] = []

    for day in range(WINDOW_DAYS):
        day_craving = _clip(baseline_craving + craving_drift * day + rng.gauss(0, 0.9), 0, 10)
        craving.append(round(day_craving))

        # Mood drifts opposite craving, loosely — not a hard formula, just a
        # believable correlation on top of its own noise.
        day_mood = _clip(baseline_mood - craving_drift * day * 1.1 + rng.gauss(0, 0.9), 1, 10)
        mood.append(round(day_mood))

        used_today.append(rng.random() < _clip(day_craving / 12.0, 0.02, 0.9))

        negative_probability = _clip(base_negative_prob + negative_drift * day, 0.02, 0.95)
        emotion_tags.append(_sample_emotion_tag(rng, negative_probability))

        completion_probability = _clip(base_completion_prob - completion_decline * day, 0.02, 0.97)
        completed.append(rng.random() < completion_probability)

    label = label_history(craving, mood, emotion_tags, completed)

    return SyntheticHistory(
        craving=craving,
        mood=mood,
        used_today=used_today,
        emotion_tags=emotion_tags,
        completed=completed,
        label=label,
    )


def generate_dataset(n_samples: int = N_SAMPLES_DEFAULT, seed: int = 42) -> list[SyntheticHistory]:
    """``n_samples`` independently generated, independently labeled synthetic
    histories. Deterministic in ``seed`` — the same seed reproduces the exact
    same dataset, the same guarantee train_emotion_classifier.py's
    split_dataset makes for its own fixed RANDOM_STATE."""
    rng = random.Random(seed)

    return [_generate_history(rng) for _ in range(n_samples)]


def main() -> None:
    dataset = generate_dataset()
    counts = Counter(history.label for history in dataset)

    print(f"Generated {len(dataset)} synthetic histories, {WINDOW_DAYS} days each:")
    for category in RISK_CATEGORIES:
        share = counts.get(category, 0) / len(dataset)
        print(f"  {category}: {counts.get(category, 0)} ({share:.1%})")


if __name__ == "__main__":
    main()
