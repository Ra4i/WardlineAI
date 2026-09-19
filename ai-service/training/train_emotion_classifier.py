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
The crisis-risk recall trade-off
---------------------------------------------------------------------------

A missed crisis-risk message (a false negative) means someone in danger gets
tagged "sad" or "neutral" and nothing downstream ever notices. A false
crisis-risk tag on an ordinary hopeless or sad message costs nothing but an
oversensitive signal — annoying at worst, once this is ever wired into a
live feature (TASK-040), never dangerous. Given that asymmetry, this script
biases toward recall over precision on crisis-risk specifically, two ways:

1. Class weights. LogisticRegression's balanced class weights (which already
   correct for this dataset's classes not being perfectly equal-sized) are
   multiplied by CRISIS_WEIGHT_BOOST for crisis-risk alone, so a training
   mistake on a crisis-risk example costs the optimizer more than the same
   mistake on any other tag.
2. Decision threshold. A plain argmax over predicted probabilities still
   lets crisis-risk lose to a narrowly more confident wrong tag. Instead,
   app/emotion_labels.apply_crisis_threshold calls a message crisis-risk if
   its predicted probability alone clears CRISIS_THRESHOLD — a lower bar
   than "must be the single most likely class" — and CRISIS_THRESHOLD itself
   is picked below by sweeping candidates against 5-fold cross-validated,
   out-of-fold predictions over the whole training pool (not a single small
   validation split — with only ~270 examples total, one held-out slice has
   too few crisis-risk rows for its recall to mean much; cross-validation
   spends every training-pool row as validation data exactly once instead)
   and keeping the *largest* threshold that still clears
   MINIMUM_CRISIS_RECALL, which is the one that costs the least precision on
   the other six tags while still meeting the recall floor.

MINIMUM_CRISIS_RECALL = 0.85 is the target this script tunes the threshold
against, and what tests/test_emotion_classifier_eval.py asserts on the
untouched test split. Justification: 0.85 means at most roughly one in seven
genuine crisis-risk messages in this evaluation would be missed. That is not
an acceptable rate for a feature that would eventually gate a real safety
response (TASK-040) — it is a floor for *this baseline*, tracked here so it
is visible and raisable once a larger, more representative dataset exists,
not a claim that 85% recall is an acceptable bar for the shipped feature.
100% is not used as the target because a threshold low enough to guarantee
it on so small a validation split would likely be near 0, i.e. "call
everything crisis-risk," which destroys the tag's meaning entirely.
"""

from pathlib import Path
from typing import Final

import joblib
import numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import classification_report, recall_score
from sklearn.model_selection import StratifiedKFold, train_test_split
from sklearn.pipeline import Pipeline
from sklearn.utils.class_weight import compute_class_weight

from app.emotion_labels import (
    CRISIS_RISK_TAG,
    DEFAULT_MODEL_PATH,
    EMOTION_TAGS,
    apply_crisis_threshold,
)
from training.dataset import EXAMPLES

RANDOM_STATE: Final[int] = 42

# Held out and never touched until final evaluation. The remaining 80% is the
# training pool: CRISIS_THRESHOLD is tuned against cross-validated
# predictions over that whole pool (see _tune_crisis_threshold), not a
# separate validation slice carved out of it.
TEST_FRACTION: Final[float] = 0.20

# Folds for the cross-validated threshold search below.
THRESHOLD_TUNING_FOLDS: Final[int] = 5

# See "The crisis-risk recall trade-off" above.
CRISIS_WEIGHT_BOOST: Final[float] = 2.0
MINIMUM_CRISIS_RECALL: Final[float] = 0.85

# Threshold candidates to sweep, highest first: the first one that clears
# MINIMUM_CRISIS_RECALL is kept, because a higher threshold costs less
# precision than a lower one that also clears the bar.
_THRESHOLD_CANDIDATES: Final[tuple[float, ...]] = tuple(
    round(candidate, 2) for candidate in np.arange(0.50, 0.04, -0.01)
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


def _predict_with_threshold(pipeline: Pipeline, texts: list[str], threshold: float) -> list[str]:
    probabilities = pipeline.predict_proba(texts)
    classes = pipeline.classes_

    predictions = []

    for row in probabilities:
        class_probabilities = dict(zip(classes, row, strict=True))
        tag, _confidence = apply_crisis_threshold(class_probabilities, threshold)
        predictions.append(tag)

    return predictions


def _tune_crisis_threshold(
    train_texts: list[str], train_labels: list[str], class_weight: dict[str, float]
) -> float:
    """The largest candidate threshold that still clears
    MINIMUM_CRISIS_RECALL on 5-fold cross-validated, out-of-fold predictions
    over the whole training pool — see "The crisis-risk recall trade-off" in
    the module docstring for why cross-validation rather than one small
    validation slice.

    Written as an explicit fold loop rather than sklearn's own
    cross_val_predict: a dict class_weight (needed for CRISIS_WEIGHT_BOOST)
    triggers a class-label/class_weight mismatch inside
    cross_val_predict's internal parallel dispatch on the scikit-learn
    version this project pins, even though fitting the identical pipeline
    directly on the identical fold does not — reproduced in isolation before
    writing this around it. Fitting each fold directly, as below, sidesteps
    it entirely and is no less clear to read.
    """
    folds = StratifiedKFold(
        n_splits=THRESHOLD_TUNING_FOLDS, shuffle=True, random_state=RANDOM_STATE
    )
    texts = np.array(train_texts, dtype=object)
    fold_labels = np.array(train_labels, dtype=object)

    out_of_fold_labels: list[str] = []
    out_of_fold_probabilities: list[dict[str, float]] = []

    for fit_index, holdout_index in folds.split(texts, fold_labels):
        fold_pipeline = build_pipeline(class_weight)
        fold_pipeline.fit(texts[fit_index].tolist(), fold_labels[fit_index].tolist())

        probabilities = fold_pipeline.predict_proba(texts[holdout_index].tolist())
        classes = fold_pipeline.classes_

        for row, true_label in zip(probabilities, fold_labels[holdout_index].tolist(), strict=True):
            out_of_fold_probabilities.append(dict(zip(classes, row, strict=True)))
            out_of_fold_labels.append(true_label)

    for candidate in _THRESHOLD_CANDIDATES:
        predictions = [
            apply_crisis_threshold(probabilities, candidate)[0]
            for probabilities in out_of_fold_probabilities
        ]
        recall = recall_score(
            out_of_fold_labels,
            predictions,
            labels=[CRISIS_RISK_TAG],
            average="micro",
            zero_division=0,
        )

        if recall >= MINIMUM_CRISIS_RECALL:
            return candidate

    # No candidate reached the floor even at the lowest threshold tried.
    # Falling back to the lowest candidate is the most recall this sweep can
    # offer; the real gate is the assertion in
    # tests/test_emotion_classifier_eval.py against the untouched test split,
    # which will fail loudly if this baseline genuinely cannot meet the bar.
    return _THRESHOLD_CANDIDATES[-1]


def train() -> None:
    texts, labels = load_dataset()
    (train_texts, train_labels), (test_texts, test_labels) = split_dataset(texts, labels)

    class_weight = _class_weights(train_labels)

    crisis_threshold = _tune_crisis_threshold(train_texts, train_labels, class_weight)

    # The pipeline that ships: fit once on the whole training pool, using the
    # threshold just tuned by cross-validation over that same pool — never
    # the test split, which this line is the first thing in this function to
    # even look at the labels of.
    final_pipeline = build_pipeline(class_weight)
    final_pipeline.fit(train_texts, train_labels)

    test_predictions = _predict_with_threshold(final_pipeline, test_texts, crisis_threshold)
    report = classification_report(
        test_labels, test_predictions, labels=list(EMOTION_TAGS), zero_division=0
    )
    crisis_recall = recall_score(
        test_labels, test_predictions, labels=[CRISIS_RISK_TAG], average="micro", zero_division=0
    )

    summary = (
        f"Dataset: {len(texts)} examples (train={len(train_texts)}, test={len(test_texts)})\n"
        f"Crisis-risk decision threshold: {crisis_threshold}\n"
        f"Crisis-risk recall on held-out test split: {crisis_recall:.3f} "
        f"(minimum required: {MINIMUM_CRISIS_RECALL})\n\n"
        f"{report}"
    )

    print(summary)

    if crisis_recall < MINIMUM_CRISIS_RECALL:
        print(
            "WARNING: crisis-risk recall on the test split is below "
            f"MINIMUM_CRISIS_RECALL ({MINIMUM_CRISIS_RECALL}). The artifact is still "
            "saved below — tests/test_emotion_classifier_eval.py is the "
            "authoritative gate and will fail on this."
        )

    DEFAULT_MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    joblib.dump(
        {
            "pipeline": final_pipeline,
            "crisis_threshold": crisis_threshold,
            "labels": list(EMOTION_TAGS),
        },
        DEFAULT_MODEL_PATH,
    )
    METRICS_REPORT_PATH.write_text(summary, encoding="utf-8")

    print(f"\nSaved model artifact to {DEFAULT_MODEL_PATH}")
    print(f"Saved metrics report to {METRICS_REPORT_PATH}")


if __name__ == "__main__":
    train()
