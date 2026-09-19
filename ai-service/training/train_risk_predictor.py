"""Trains the baseline risk-prediction model and saves it to
models/risk_predictor.joblib.

Run from the ai-service directory:

    python -m training.train_risk_predictor

---------------------------------------------------------------------------
Data
---------------------------------------------------------------------------

Trained entirely on training/generate_synthetic_risk_data.py's simulated
histories, labeled by its documented heuristic — never on real user
outcomes. See that module's docstring for the full heuristic and
ai-service/README.md's Model Limitations section for what that means before
this ships anywhere real.

---------------------------------------------------------------------------
Model
---------------------------------------------------------------------------

Eight engineered features (app/risk_predictor_labels.FEATURE_NAMES) feeding a
multinomial LogisticRegression behind a StandardScaler — deliberately the
smallest model that can separate three classes on this feature set, so the
whole pipeline stays explainable end to end: eight numbers in, one of three
categories and a probability out, with no interaction the training script
itself did not choose. A shallow GradientBoostingClassifier was the
documented alternative and would likely score a point or two higher on this
synthetic data, at the cost of losing the "explain it in an interview"
property this baseline is built for.

class_weight="balanced" rather than hand-tuned per-class weights (contrast
train_emotion_classifier.py's crisis-risk boost): unlike the emotion
taxonomy, no one category here is a categorically worse miss than the
others in the way a missed crisis-risk message is, so there is no
documented asymmetry to bias the loss toward — only the ordinary imbalance
from the synthetic generator's realistic "most days are stable" class split,
which "balanced" alone corrects for.
"""

import json
from datetime import UTC, datetime
from pathlib import Path
from typing import Final

import joblib
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import accuracy_score, f1_score
from sklearn.model_selection import train_test_split
from sklearn.pipeline import Pipeline
from sklearn.preprocessing import StandardScaler

from app.risk_predictor_labels import (
    DEFAULT_MODEL_PATH,
    FEATURE_NAMES,
    RISK_CATEGORIES,
    build_features,
    feature_vector,
)
from training.generate_synthetic_risk_data import (
    N_SAMPLES_DEFAULT,
    SyntheticHistory,
    generate_dataset,
)

RANDOM_STATE: Final[int] = 42
TEST_FRACTION: Final[float] = 0.20

# The floor this baseline must clear on its held-out test split — tracked
# here so it is visible and raisable, the same role
# train_emotion_classifier.MINIMUM_CRISIS_RECALL plays for that model.
# tests/test_risk_predictor_metrics.py is the authoritative gate, reading
# these back out of the saved metrics JSON rather than re-training.
#
# Set below this baseline's actual measured performance (accuracy ~0.75,
# macro F1 ~0.69 with RANDOM_STATE above) rather than at some ideal target:
# the heuristic's half-window comparison and the model's whole-window
# rolling/trend features are related but not identical arithmetic (see
# generate_synthetic_risk_data's docstring), so some irreducible label/feature
# mismatch is expected by design, not a bug to chase to 1.0. A GradientBoostingClassifier
# was tried and did not clear this floor by a meaningfully larger margin at
# comparable depth — see the model docstring above.
MINIMUM_TEST_ACCURACY: Final[float] = 0.70
MINIMUM_TEST_F1_MACRO: Final[float] = 0.65

METRICS_PATH: Final[Path] = DEFAULT_MODEL_PATH.parent / "risk_predictor_metrics.json"


def _feature_matrix(histories: list[SyntheticHistory]) -> tuple[list[list[float]], list[str]]:
    rows = [
        feature_vector(
            build_features(
                craving=history.craving,
                mood=history.mood,
                used_today=history.used_today,
                emotion_tags=history.emotion_tags,
                completed=history.completed,
            )
        )
        for history in histories
    ]
    labels = [history.label for history in histories]

    return rows, labels


def build_pipeline() -> Pipeline:
    return Pipeline(
        [
            ("scaler", StandardScaler()),
            (
                "classifier",
                LogisticRegression(
                    max_iter=1000,
                    class_weight="balanced",
                    random_state=RANDOM_STATE,
                ),
            ),
        ]
    )


def train() -> None:
    histories = generate_dataset(N_SAMPLES_DEFAULT, seed=RANDOM_STATE)
    features, labels = _feature_matrix(histories)

    train_features, test_features, train_labels, test_labels = train_test_split(
        features,
        labels,
        test_size=TEST_FRACTION,
        random_state=RANDOM_STATE,
        stratify=labels,
    )

    pipeline = build_pipeline()
    pipeline.fit(train_features, train_labels)

    train_predictions = pipeline.predict(train_features)
    test_predictions = pipeline.predict(test_features)

    train_accuracy = accuracy_score(train_labels, train_predictions)
    test_accuracy = accuracy_score(test_labels, test_predictions)
    train_f1 = f1_score(train_labels, train_predictions, average="macro")
    test_f1 = f1_score(test_labels, test_predictions, average="macro")

    print(f"Train accuracy: {train_accuracy:.3f}  |  Test accuracy: {test_accuracy:.3f}")
    print(f"Train F1 (macro): {train_f1:.3f}  |  Test F1 (macro): {test_f1:.3f}")

    if test_accuracy < MINIMUM_TEST_ACCURACY or test_f1 < MINIMUM_TEST_F1_MACRO:
        print(
            "WARNING: held-out metrics are below the documented minimum "
            f"(accuracy >= {MINIMUM_TEST_ACCURACY}, macro F1 >= {MINIMUM_TEST_F1_MACRO}). "
            "The artifact is still saved below — tests/test_risk_predictor_metrics.py "
            "is the authoritative gate and will fail on this."
        )

    DEFAULT_MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
    joblib.dump(
        {
            "pipeline": pipeline,
            "labels": list(RISK_CATEGORIES),
            "feature_names": list(FEATURE_NAMES),
        },
        DEFAULT_MODEL_PATH,
    )

    metrics = {
        "train_accuracy": round(float(train_accuracy), 4),
        "test_accuracy": round(float(test_accuracy), 4),
        "train_f1_macro": round(float(train_f1), 4),
        "test_f1_macro": round(float(test_f1), 4),
        "minimum_test_accuracy": MINIMUM_TEST_ACCURACY,
        "minimum_test_f1_macro": MINIMUM_TEST_F1_MACRO,
        "feature_names": list(FEATURE_NAMES),
        "labels": list(RISK_CATEGORIES),
        "n_train_samples": len(train_features),
        "n_test_samples": len(test_features),
        "training_date": datetime.now(UTC).isoformat(),
        "trained_on": (
            "synthetic data only, generated by "
            "training/generate_synthetic_risk_data.py and labeled by its "
            "documented heuristic — not real user outcomes. See "
            "ai-service/README.md's Model Limitations section."
        ),
    }

    metrics_text = json.dumps(metrics, indent=2, ensure_ascii=False) + "\n"
    METRICS_PATH.write_text(metrics_text, encoding="utf-8")

    print(f"\nSaved model artifact to {DEFAULT_MODEL_PATH}")
    print(f"Saved metrics report to {METRICS_PATH}")


if __name__ == "__main__":
    train()
