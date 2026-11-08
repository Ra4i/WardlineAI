"""WardlineAI's fixed emotion taxonomy, and the three-tier crisis decision
rule built on top of it.

Kept dependency-free on purpose: training/train_emotion_classifier.py (which
needs scikit-learn and joblib), app/emotion_classifier.py (which needs
joblib to load the trained artifact) and this project's tests (which need
neither, to check the taxonomy and the decision rule as pure functions) all
import this module, and none of them should be forced to install scikit-learn
just to see what the seven tags are.
"""

from pathlib import Path
from typing import Final

EMOTION_TAGS: Final[tuple[str, ...]] = (
    "neutral",
    "sad",
    "anxious",
    "angry",
    "hopeless",
    "hopeful",
    "crisis-risk",
)

CRISIS_RISK_TAG: Final[str] = "crisis-risk"

NEUTRAL_TAG: Final[str] = "neutral"

DEFAULT_MODEL_PATH: Final[Path] = (
    Path(__file__).resolve().parent.parent / "models" / "emotion_classifier.joblib"
)


CRISIS_TIER_NONE: Final[str] = "none"
CRISIS_TIER_SOFT: Final[str] = "soft"
CRISIS_TIER_FULL: Final[str] = "full"

CRISIS_TIERS: Final[tuple[str, ...]] = (CRISIS_TIER_NONE, CRISIS_TIER_SOFT, CRISIS_TIER_FULL)


def decide_emotion(
    class_probabilities: dict[str, float],
    *,
    full_threshold: float,
    soft_threshold: float,
) -> tuple[str, float, str]:
    """One message's stored tag, its confidence, and which crisis tier it falls in.

    Returns ``(tag, confidence, tier)``.

    crisis-risk is produced by the thresholds alone and can never win by being
    the most likely class. That is deliberate: on this dataset crisis-risk
    carried the largest class bias, so with plain argmax an ordinary question
    whose known words contributed nothing ("Помниш ли как се казва кучето
    ми?") came back crisis-risk on the bias alone. Every tag below the full
    threshold is therefore the best of the other six.

    The three tiers, and what the backend does with each:

    full  crisis probability >= ``full_threshold``. The stored tag is
          crisis-risk and the turn gets the full crisis response: the 112
          pointer and the crisis override, the same as a CrisisKeywords hit.
    soft  ``soft_threshold`` <= probability < ``full_threshold``. Not enough
          to assert a crisis, too much to ignore. The stored tag is the best
          non-crisis tag, there is no pointer and no override, and the chat
          prompt gains one gentle check-in line (see chat_prompts).
    none  below ``soft_threshold``. An ordinary turn.

    Both thresholds come from configuration (app/config.py), not from the
    artifact: they are an operational setting, and the pair is chosen on
    training/tuning_set.py, never on the held-out evaluation sets.
    """
    crisis_probability = class_probabilities.get(CRISIS_RISK_TAG, 0.0)

    if crisis_probability >= full_threshold:
        return CRISIS_RISK_TAG, crisis_probability, CRISIS_TIER_FULL

    others = {
        tag: probability
        for tag, probability in class_probabilities.items()
        if tag != CRISIS_RISK_TAG
    }

    # Only possible if a caller passes crisis-risk alone; the fitted pipeline
    # always has all seven.
    if not others:
        return NEUTRAL_TAG, 0.0, CRISIS_TIER_NONE

    best_tag, best_probability = max(others.items(), key=lambda item: item[1])

    tier = CRISIS_TIER_SOFT if crisis_probability >= soft_threshold else CRISIS_TIER_NONE

    return best_tag, best_probability, tier
