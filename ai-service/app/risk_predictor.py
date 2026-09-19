"""Loads the trained risk-prediction model once and scores a signals bundle
against WardlineAI's three-category risk taxonomy.

This, and app/emotion_classifier.py, are the two ML-inference modules this
service runs: an artifact trained offline
(training/train_risk_predictor.py produced this one, on synthetic data —
see ai-service/README.md's Model Limitations section before trusting a
prediction from it), never a live call to an external model and never a
database read — the same statelessness every endpoint in app/main.py already
holds to.
"""

from dataclasses import dataclass
from pathlib import Path

import joblib

from app.risk_predictor_labels import (
    DEFAULT_MODEL_PATH,
    FEATURE_NAMES,
    MINIMUM_DIARY_DAYS,
    RISK_CATEGORIES,
    STATUS_NOT_ENOUGH_DATA,
    STATUS_OK,
    build_features,
    feature_vector,
)
from app.risk_strategies import STRATEGIES


class RiskPredictorError(RuntimeError):
    """The model artifact could not be loaded, or does not match this
    service's taxonomy or feature set. Raised out of RiskPredictor.__init__,
    which app/main.py calls at startup rather than on the first request — an
    untrained or missing artifact must crash the process immediately, not
    serve guesses until someone notices."""


@dataclass(frozen=True)
class RiskAssessment:
    """One bundle's outcome. ``prediction``, ``confidence`` and ``strategy``
    are only ever set together, and only when ``status`` is STATUS_OK — a
    thin diary history gets none of the three rather than a low-confidence
    guess dressed up as one; see as_dict."""

    status: str
    days_provided: int
    minimum_days: int
    prediction: str | None = None
    confidence: float | None = None
    strategy: str | None = None

    def as_dict(self) -> dict[str, object]:
        body: dict[str, object] = {
            "status": self.status,
            "daysProvided": self.days_provided,
            "minimumDays": self.minimum_days,
        }

        if self.status == STATUS_OK:
            body["prediction"] = self.prediction
            body["confidence"] = round(self.confidence, 4) if self.confidence is not None else None
            body["strategy"] = self.strategy

        return body


class RiskPredictor:
    """Wraps one loaded artifact — a scikit-learn pipeline plus the label and
    feature-name order training/train_risk_predictor.py saved alongside it.
    Constructed once at app startup (see app/main.py) and reused for every
    request, the same lifecycle app/emotion_classifier.EmotionClassifier
    holds to and for the same reason: deserializing the joblib artifact from
    disk on every call would be pure waste.
    """

    def __init__(self, model_path: Path = DEFAULT_MODEL_PATH) -> None:
        try:
            artifact = joblib.load(model_path)
        except FileNotFoundError as error:
            raise RiskPredictorError(
                f"No risk predictor artifact at '{model_path}'. Run "
                "'python -m training.train_risk_predictor' from the ai-service "
                "directory before starting this service."
            ) from error
        except Exception as error:
            # Any other load failure — a corrupt file, a pickle/version
            # mismatch — must fail startup exactly as loudly as a missing
            # file. Silently falling back to "no model" would mean serving
            # untrained, meaningless predictions with no signal that
            # anything is wrong.
            raise RiskPredictorError(
                f"The risk predictor artifact at '{model_path}' could not be loaded: {error}"
            ) from error

        pipeline = artifact.get("pipeline") if isinstance(artifact, dict) else None
        labels = artifact.get("labels") if isinstance(artifact, dict) else None
        feature_names = artifact.get("feature_names") if isinstance(artifact, dict) else None

        if pipeline is None or labels is None or feature_names is None:
            raise RiskPredictorError(
                f"The risk predictor artifact at '{model_path}' is missing the "
                "expected 'pipeline', 'labels' or 'feature_names' entry — it was "
                "not produced by training/train_risk_predictor.py."
            )

        if tuple(labels) != RISK_CATEGORIES:
            raise RiskPredictorError(
                f"The risk predictor artifact at '{model_path}' was trained on a "
                f"different label set {tuple(labels)} than this service's taxonomy "
                f"{RISK_CATEGORIES}. Retrain before starting this service."
            )

        if tuple(feature_names) != FEATURE_NAMES:
            raise RiskPredictorError(
                f"The risk predictor artifact at '{model_path}' was trained on a "
                f"different feature set {tuple(feature_names)} than this service "
                f"computes {FEATURE_NAMES}. Retrain before starting this service."
            )

        self._pipeline = pipeline

    def assess(
        self,
        craving: list[int],
        mood: list[int],
        used_today: list[bool],
        emotion_tags: list[str],
        completed: list[bool],
    ) -> RiskAssessment:
        """One bundle's assessment. ``craving``, ``mood`` and ``used_today``
        must be the same length — one entry per diary day, oldest first;
        ``emotion_tags`` and ``completed`` may be shorter or empty. Fewer
        diary days than MINIMUM_DIARY_DAYS and no model is called at all —
        see RiskAssessment's docstring for why."""
        days_provided = len(craving)

        if days_provided < MINIMUM_DIARY_DAYS:
            return RiskAssessment(
                status=STATUS_NOT_ENOUGH_DATA,
                days_provided=days_provided,
                minimum_days=MINIMUM_DIARY_DAYS,
            )

        features = build_features(
            craving=craving,
            mood=mood,
            used_today=used_today,
            emotion_tags=emotion_tags,
            completed=completed,
        )
        row = [feature_vector(features)]

        probabilities = self._pipeline.predict_proba(row)[0]
        class_probabilities = dict(zip(self._pipeline.classes_, probabilities, strict=True))

        prediction, confidence = max(class_probabilities.items(), key=lambda item: item[1])

        return RiskAssessment(
            status=STATUS_OK,
            days_provided=days_provided,
            minimum_days=MINIMUM_DIARY_DAYS,
            prediction=prediction,
            confidence=float(confidence),
            strategy=STRATEGIES[prediction],
        )
