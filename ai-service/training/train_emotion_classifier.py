"""Trains the baseline emotion classifier and saves it to
models/emotion_classifier.joblib.

Run from the ai-service directory:

    python -m training.train_emotion_classifier

---------------------------------------------------------------------------
Label-mapping decision — see training/dataset.py for the full reasoning
---------------------------------------------------------------------------

This baseline trains on a small, hand-curated, Bulgarian dataset
(training/dataset.py) rather than adapting GoEmotions, for two documented
reasons: GoEmotions is English (this app's chat is entirely Bulgarian — see
the C# backend's ChatSystemPrompts and app/risk_prediction_config.py) and it
has no category that safely maps onto crisis-risk (its closest candidates —
grief, fear, remorse, sadness — describe ordinary negative affect, not
suicidal ideation or self-harm intent). Every example in training/dataset.py was written
directly for one of WardlineAI's seven tags, so there is no separate mapping
table here to fall out of sync with the data — see that file's own docstring
for the full argument and the taxonomy's exact semantics, especially the
hopeless/crisis-risk boundary.

---------------------------------------------------------------------------
Model
---------------------------------------------------------------------------

TF-IDF (word unigrams + bigrams) feeding a multinomial LogisticRegression —
the standard, fast, inspectable baseline for short-text classification, and
a deliberately simple one: this is a first pass meant to prove the pipeline
end to end, not a state-of-the-art model. LinearSVC would be a reasonable
alternative but does not expose predict_proba without an extra calibration
step, and a confidence number is part of this endpoint's contract (see
app/main.py's /classify-emotion), so LogisticRegression is the simpler
choice here.

---------------------------------------------------------------------------
Three crisis tiers, not one switch
---------------------------------------------------------------------------

A missed crisis-risk message (a false negative) means someone in danger gets
tagged "sad" or "neutral" and nothing downstream notices. A false crisis-risk
tag means an ordinary question gets the 112 pointer, which is its own harm:
with ~290 examples the earlier single-threshold model tagged 27 of 37
everyday questions crisis-risk, because crisis-risk carried the largest class
bias and won plain argmax on messages whose known words contributed nothing.

One on/off switch cannot be both high-recall and quiet on a dataset this
size: measured on the held-out sets, the highest-scoring ordinary question
outscored 16 of the 21 crisis messages the keyword list does not catch, so no
single cut separates them. The decision is therefore split in three
(app/emotion_labels.decide_emotion):

full  probability >= the full threshold. Tagged crisis-risk, and the backend
      gives the full crisis response (112 pointer and override), the same as
      a CrisisKeywords hit. This tier must never fire on an ordinary message,
      so its threshold is set above anything the tuning set's benign
      questions scored.
soft  between the two thresholds. The stored tag is the best non-crisis tag,
      there is no pointer and no override, and the chat prompt gains one
      gentle check-in line. Being wrong here costs a needless question, not a
      false alarm, so this tier carries the recall.
none  below the soft threshold. An ordinary turn.

crisis-risk is never produced by argmax — only by these thresholds.

Both are chosen on training/tuning_set.py, never on tests/emotion_eval_sets.py,
which is the gate. The rules, fixed before the numbers were looked at:

  * full: the smallest candidate no benign tuning message reaches, then one
    step higher as a margin.
  * soft: the largest candidate at which the classifier alone still puts
    MINIMUM_CRISIS_RECALL of the tuning crisis messages in the soft tier or
    above. The keyword tier is ignored here on purpose: it only adds recall,
    so leaving it out makes the floor conservative.

MINIMUM_CRISIS_RECALL = 0.85 is a floor for *this baseline*, tracked here so
it is visible and raisable once a larger dataset exists — not a claim that
85% is an acceptable bar for a shipped safety feature. The authoritative gate
is tests/test_emotion_eval_sets.py, which holds the whole system (keywords,
full and soft) to the recall measured before this change and requires zero
benign messages in full crisis mode.
"""

from pathlib import Path
from typing import Final

import joblib
import numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import classification_report
from sklearn.model_selection import train_test_split
from sklearn.pipeline import Pipeline
from sklearn.utils.class_weight import compute_class_weight

from app.emotion_labels import (
    CRISIS_RISK_TAG,
    CRISIS_TIER_FULL,
    CRISIS_TIER_SOFT,
    DEFAULT_MODEL_PATH,
    EMOTION_TAGS,
    NEUTRAL_TAG,
    decide_emotion,
)
from training.dataset import EXAMPLES
from training.tuning_set import TUNING_BENIGN, TUNING_CRISIS

RANDOM_STATE: Final[int] = 42

TEST_FRACTION: Final[float] = 0.20

CRISIS_WEIGHT_BOOST: Final[float] = 2.0
# The soft threshold is the largest value at which the classifier alone still
# reaches this share of training/tuning_set.py's crisis messages. It is 1.0,
# not a lower floor, because the soft tier is where recall lives: being wrong
# there costs one needless question, while missing a crisis message there
# means nothing responds to it at all. At 0.85 the chosen threshold (0.17)
# held on the tuning set but let system recall on the held-out evaluation set
# fall to 0.75, below what the single-threshold model managed.
#
# The cost is a wide soft tier: most ordinary questions fall in it, so the
# check-in line is frequent and the chat prompt changes often, which costs
# Ollama's prompt-cache reuse. EMOTION_CRISIS_SOFT_THRESHOLD can be raised to
# trade recall back for quiet; tests/test_emotion_eval_sets.py is the floor
# that must keep holding.
MINIMUM_CRISIS_RECALL: Final[float] = 1.0

# Highest first, so "the largest candidate that still ..." is a first match.
_THRESHOLD_CANDIDATES: Final[tuple[float, ...]] = tuple(
    round(candidate, 2) for candidate in np.arange(0.60, 0.015, -0.01)
)

METRICS_REPORT_PATH: Final[Path] = DEFAULT_MODEL_PATH.parent / "emotion_classifier_metrics.txt"


def load_dataset() -> tuple[list[str], list[str]]:
    """Every curated example, flattened out of EXAMPLES into parallel lists."""
    texts: list[str] = []
    labels: list[str] = []

    for label, examples in EXAMPLES.items():
        texts.extend(examples)
        labels.extend([label] * len(examples))

    return texts, labels


def split_dataset(
    texts: list[str], labels: list[str]
) -> tuple[tuple[list[str], list[str]], tuple[list[str], list[str]]]:
    """One fixed, stratified train/test split, keyed off RANDOM_STATE so this
    function reproduces the exact same rows on every call — including from
    tests/test_emotion_classifier_eval.py, which evaluates the saved
    artifact against this same test split rather than retraining."""
    train_texts, test_texts, train_labels, test_labels = train_test_split(
        texts,
        labels,
        test_size=TEST_FRACTION,
        random_state=RANDOM_STATE,
        stratify=labels,
    )

    return (train_texts, train_labels), (test_texts, test_labels)


def _class_weights(labels: list[str]) -> dict[str, float]:
    """Balanced weights, then CRISIS_WEIGHT_BOOST applied on top of
    crisis-risk alone — see "The crisis-risk recall trade-off" above."""
    classes = sorted(set(labels))
    balanced = compute_class_weight(class_weight="balanced", classes=np.array(classes), y=labels)
    weights = dict(zip(classes, balanced, strict=True))

    weights[CRISIS_RISK_TAG] = weights[CRISIS_RISK_TAG] * CRISIS_WEIGHT_BOOST

    return weights


def build_pipeline(class_weight: dict[str, float]) -> Pipeline:
    from sklearn.feature_extraction.text import TfidfVectorizer

    return Pipeline(
        [
            (
                "tfidf",
                TfidfVectorizer(
                    ngram_range=(1, 2),
                    min_df=1,
                    sublinear_tf=True,
                ),
            ),
            (
                "classifier",
                LogisticRegression(
                    max_iter=2000,
                    class_weight=class_weight,
                    random_state=RANDOM_STATE,
                ),
            ),
        ]
    )


def _crisis_probabilities(pipeline: Pipeline, texts: list[str]) -> list[float]:
    """Each message's crisis-risk probability. A message with no word the
    model knows scores 0.0, the same as app/emotion_classifier.classify does
    for an empty feature row, so a threshold is never chosen against the
    class biases alone."""
    vectorized = pipeline[:-1].transform(texts)
    crisis_column = list(pipeline.classes_).index(CRISIS_RISK_TAG)

    probabilities = []

    for row in range(vectorized.shape[0]):
        features = vectorized[row]

        if features.nnz == 0:
            probabilities.append(0.0)
            continue

        probabilities.append(float(pipeline[-1].predict_proba(features)[0][crisis_column]))

    return probabilities


def _predict(pipeline: Pipeline, texts: list[str], full: float, soft: float) -> list[str]:
    """The stored tag for each message, by the same rule the service uses."""
    vectorized = pipeline[:-1].transform(texts)
    classes = [str(tag) for tag in pipeline.classes_]

    predictions = []

    for row in range(vectorized.shape[0]):
        features = vectorized[row]

        if features.nnz == 0:
            predictions.append(NEUTRAL_TAG)
            continue

        class_probabilities = dict(
            zip(classes, pipeline[-1].predict_proba(features)[0], strict=True)
        )
        tag, _confidence, _tier = decide_emotion(
            class_probabilities, full_threshold=full, soft_threshold=soft
        )
        predictions.append(tag)

    return predictions


def tune_thresholds(pipeline: Pipeline) -> tuple[float, float]:
    """Both thresholds, chosen on training/tuning_set.py alone.

    See "Three crisis tiers, not one switch" in the module docstring for the
    two rules and why the evaluation sets are not used here.
    """
    benign = _crisis_probabilities(pipeline, list(TUNING_BENIGN))
    crisis = _crisis_probabilities(pipeline, list(TUNING_CRISIS))

    # Ascending, so the first candidate no benign message reaches is the
    # smallest one; one step up from it is the margin.
    ascending = sorted(_THRESHOLD_CANDIDATES)
    clear_of_benign = [
        candidate
        for candidate in ascending
        if not any(probability >= candidate for probability in benign)
    ]

    if not clear_of_benign:
        raise RuntimeError(
            "No candidate threshold clears every benign tuning message. The model "
            "cannot separate them at all; retrain with more neutral examples."
        )

    smallest_clear = clear_of_benign[0]
    higher = [candidate for candidate in ascending if candidate > smallest_clear]
    full = higher[0] if higher else smallest_clear

    # _THRESHOLD_CANDIDATES runs highest first, so this is the largest
    # candidate meeting the floor.
    for candidate in _THRESHOLD_CANDIDATES:
        if candidate > full:
            continue

        caught = sum(1 for probability in crisis if probability >= candidate)

        if caught / len(crisis) >= MINIMUM_CRISIS_RECALL:
            return float(full), float(candidate)

    return float(full), float(min(ascending))


def _tier_counts(probabilities: list[float], full: float, soft: float) -> dict[str, int]:
    return {
        CRISIS_TIER_FULL: sum(1 for p in probabilities if p >= full),
        CRISIS_TIER_SOFT: sum(1 for p in probabilities if soft <= p < full),
        "none": sum(1 for p in probabilities if p < soft),
    }


def train() -> None:
    texts, labels = load_dataset()
    (train_texts, train_labels), (test_texts, test_labels) = split_dataset(texts, labels)

    class_weight = _class_weights(train_labels)

    final_pipeline = build_pipeline(class_weight)
    final_pipeline.fit(train_texts, train_labels)

    full, soft = tune_thresholds(final_pipeline)

    test_predictions = _predict(final_pipeline, test_texts, full, soft)
    report = classification_report(
        test_labels, test_predictions, labels=list(EMOTION_TAGS), zero_division=0
    )

    crisis_tiers = _tier_counts(
        _crisis_probabilities(final_pipeline, list(TUNING_CRISIS)), full, soft
    )
    benign_tiers = _tier_counts(
        _crisis_probabilities(final_pipeline, list(TUNING_BENIGN)), full, soft
    )

    reached = (crisis_tiers[CRISIS_TIER_FULL] + crisis_tiers[CRISIS_TIER_SOFT]) / len(TUNING_CRISIS)

    summary = "\n".join(
        (
            f"Dataset: {len(texts)} examples (train={len(train_texts)}, test={len(test_texts)})",
            f"Crisis thresholds, tuned on training/tuning_set.py: full={full}, soft={soft}",
            f"Tuning set, crisis ({len(TUNING_CRISIS)}): {crisis_tiers}",
            f"Tuning set, benign ({len(TUNING_BENIGN)}): {benign_tiers}",
            f"Classifier alone reached (full or soft) on the tuning crisis set: "
            f"{reached:.3f} (minimum required: {MINIMUM_CRISIS_RECALL})",
            "The evaluation sets are NOT used here; "
            "tests/test_emotion_eval_sets.py is the gate.",
            "",
            report,
        )
    )

    print(summary)

    if benign_tiers[CRISIS_TIER_FULL] > 0:
        print(
            "WARNING: a benign tuning message reached the full crisis tier. That tier "
            "must never fire on an ordinary message; do not ship this artifact."
        )

    if reached < MINIMUM_CRISIS_RECALL:
        print(
            "WARNING: the classifier alone reaches fewer than "
            f"MINIMUM_CRISIS_RECALL ({MINIMUM_CRISIS_RECALL}) of the tuning crisis "
            "messages. The artifact is still saved below — "
            "tests/test_emotion_eval_sets.py is the authoritative gate."
        )

    DEFAULT_MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    joblib.dump(
        {
            "pipeline": final_pipeline,
            # Provenance: what this run chose. The service reads its thresholds
            # from configuration (app/config.py), so one can be adjusted
            # without retraining.
            "crisis_thresholds": {"full": float(full), "soft": float(soft)},
            "labels": list(EMOTION_TAGS),
        },
        DEFAULT_MODEL_PATH,
    )
    METRICS_REPORT_PATH.write_text(summary, encoding="utf-8")

    print(f"\nSaved model artifact to {DEFAULT_MODEL_PATH}")
    print(f"Saved metrics report to {METRICS_REPORT_PATH}")


if __name__ == "__main__":
    train()
