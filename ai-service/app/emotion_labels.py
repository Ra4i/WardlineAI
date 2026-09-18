"""WardlineAI's fixed emotion taxonomy, and the recall-biasing decision rule
built on top of it.

Kept dependency-free on purpose: training/train_emotion_classifier.py (which
needs scikit-learn and joblib), app/emotion_classifier.py (which needs
joblib to load the trained artifact) and this project's tests (which need
neither, to check the taxonomy and the decision rule as pure functions) all
import this module, and none of them should be forced to install scikit-learn
just to see what the seven tags are.
"""

from pathlib import Path
from typing import Final

# The seven tags every part of the classifier agrees on — the training
# script's label mapping targets these, the saved artifact's ``labels`` entry
# must match them exactly (see EmotionClassifier), and the endpoint can only
# ever return one of these strings.
EMOTION_TAGS: Final[tuple[str, ...]] = (
    "neutral",
    "sad",
    "anxious",
    "angry",
    "hopeless",
    "hopeful",
    "crisis-risk",
)

# The one tag false negatives on are worse than false positives on — see
# apply_crisis_threshold below and the trade-off documented in
# train_emotion_classifier.py.
CRISIS_RISK_TAG: Final[str] = "crisis-risk"

# Where the trained artifact lives by default. A single constant rather than
# a literal repeated in the training script, the Settings default and the
# inference module, so the three can never quietly point at different files.
DEFAULT_MODEL_PATH: Final[Path] = (
    Path(__file__).resolve().parent.parent / "models" / "emotion_classifier.joblib"
)


def apply_crisis_threshold(
    class_probabilities: dict[str, float], crisis_threshold: float
) -> tuple[str, float]:
    """The decision rule that turns a classifier's raw probabilities into one
    tag, biased toward never missing crisis-risk even at the cost of calling
    it too often.

    An ordinary multiclass classifier just returns argmax — whichever class
    scored highest. That is wrong for this taxonomy specifically: a
    false negative on crisis-risk (someone in danger, tagged as merely "sad")
    is a categorically worse failure than a false positive (someone tagged
    crisis-risk who was not), so crisis-risk is allowed to win on a lower bar
    than every other tag has to clear. ``crisis_threshold`` is chosen by
    train_emotion_classifier.py, tuned against a held-out validation split
    so that crisis-risk recall clears its documented minimum, and saved
    alongside the model rather than hardcoded here — the number belongs with
    the training run that justified it.

    ``class_probabilities`` is every tag's predicted probability for one
    message, keyed by tag — see EmotionClassifier.classify, which builds this
    from the fitted pipeline's own ``classes_`` order rather than assuming one.
    """
    crisis_probability = class_probabilities.get(CRISIS_RISK_TAG, 0.0)

    if crisis_probability >= crisis_threshold:
        return CRISIS_RISK_TAG, crisis_probability

    best_tag, best_probability = max(class_probabilities.items(), key=lambda item: item[1])

    return best_tag, best_probability
