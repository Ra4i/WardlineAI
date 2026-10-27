"""Loads the trained emotion classifier once and classifies free text
against WardlineAI's fixed emotion taxonomy.

This, and app/risk_predictor.py, are the two ML-inference modules this
service runs: an artifact trained offline
(training/train_emotion_classifier.py produced this one), never a live call
to an external model and never a database read — the same statelessness
every endpoint in app/main.py already holds to.
"""

from dataclasses import dataclass
from pathlib import Path

import joblib

from app.emotion_labels import (
    DEFAULT_MODEL_PATH,
    EMOTION_TAGS,
    NEUTRAL_TAG,
    apply_crisis_threshold,
)


class EmotionClassifierError(RuntimeError):
    """The model artifact could not be loaded, or does not match this
    service's taxonomy. Raised out of EmotionClassifier.__init__, which
    app/main.py calls at startup rather than on the first request — an
    untrained or missing artifact must crash the process immediately, not
    serve guesses until someone notices."""


@dataclass(frozen=True)
class EmotionResult:
    tag: str
    confidence: float

    def as_dict(self) -> dict[str, object]:
        return {"tag": self.tag, "confidence": round(self.confidence, 4)}


class EmotionClassifier:
    """Wraps one loaded artifact — a scikit-learn pipeline plus the tuned
    crisis-risk decision threshold, exactly as
    training/train_emotion_classifier.py saved them together. Constructed
    once at app startup (see app/main.py) and reused for every request:
    deserializing the joblib artifact from disk on every call would be pure
    waste, and a fresh pipeline per request would not even be a different
    pipeline — the weights are fixed once training is done.
    """

    def __init__(self, model_path: Path = DEFAULT_MODEL_PATH) -> None:
        try:
            artifact = joblib.load(model_path)
        except FileNotFoundError as error:
            raise EmotionClassifierError(
                f"No emotion classifier artifact at '{model_path}'. Run "
                "'python -m training.train_emotion_classifier' from the ai-service "
                "directory before starting this service."
            ) from error
        except Exception as error:
            raise EmotionClassifierError(
                f"The emotion classifier artifact at '{model_path}' could not be "
                f"loaded: {error}"
            ) from error

        pipeline = artifact.get("pipeline") if isinstance(artifact, dict) else None
        threshold = artifact.get("crisis_threshold") if isinstance(artifact, dict) else None
        labels = artifact.get("labels") if isinstance(artifact, dict) else None

        if pipeline is None or threshold is None or labels is None:
            raise EmotionClassifierError(
                f"The emotion classifier artifact at '{model_path}' is missing "
                "the expected 'pipeline', 'crisis_threshold' or 'labels' entry — "
                "it was not produced by training/train_emotion_classifier.py."
            )

        if tuple(labels) != EMOTION_TAGS:
            raise EmotionClassifierError(
                f"The emotion classifier artifact at '{model_path}' was trained "
                f"on a different label set {tuple(labels)} than this service's "
                f"taxonomy {EMOTION_TAGS}. Retrain before starting this service."
            )

        self._pipeline = pipeline
        self._threshold = threshold

    def classify(self, text: str) -> EmotionResult:
        """One message's tag and confidence. ``text`` is assumed already
        validated as non-empty — see /classify-emotion in app/main.py, which
        is the only caller and rejects an empty message before this is ever
        reached."""
        features = self._pipeline[:-1].transform([text])

        # Not one word the model was trained on (English, "ok", emoji): its
        # probabilities would be the class biases alone, and crisis-risk has
        # the largest, so every such message used to come back crisis-risk.
        # No evidence is neutral, with zero confidence. Crisis phrases in
        # English or Latin script are caught before this by the backend's
        # CrisisKeywords, which is what that check exists for.
        if features.nnz == 0:
            return EmotionResult(tag=NEUTRAL_TAG, confidence=0.0)

        probabilities = self._pipeline[-1].predict_proba(features)[0]
        class_probabilities = dict(zip(self._pipeline.classes_, probabilities, strict=True))

        tag, confidence = apply_crisis_threshold(class_probabilities, self._threshold)

        return EmotionResult(tag=tag, confidence=float(confidence))
