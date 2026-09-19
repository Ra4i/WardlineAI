import os
from dataclasses import dataclass
from pathlib import Path

from app.emotion_labels import DEFAULT_MODEL_PATH as DEFAULT_EMOTION_MODEL_PATH
from app.risk_predictor_labels import DEFAULT_MODEL_PATH as DEFAULT_RISK_MODEL_PATH


@dataclass(frozen=True)
class Settings:
    """Runtime configuration, read once from the process environment."""

    environment: str
    # The AI service is stateless and owns no data: the backend is the only
    # part that talks to PostgreSQL. This is here purely so a misconfigured
    # deployment that hands us a connection string fails loudly at startup.
    database_url: str | None

    # Overridable so a test can point this at a missing or malformed file
    # and assert that app startup fails loudly rather than silently serving
    # garbage predictions — see EmotionClassifier. Every real deployment
    # leaves this at its default, DEFAULT_EMOTION_MODEL_PATH.
    emotion_model_path: Path

    # Same override reasoning as emotion_model_path above, for
    # app.risk_predictor.RiskPredictor.
    risk_model_path: Path

    @classmethod
    def from_env(cls) -> "Settings":
        return cls(
            environment=os.getenv("WARDLINE_ENV", "development"),
            database_url=os.getenv("DATABASE_URL") or None,
            emotion_model_path=Path(os.environ["EMOTION_MODEL_PATH"])
            if os.getenv("EMOTION_MODEL_PATH")
            else DEFAULT_EMOTION_MODEL_PATH,
            risk_model_path=Path(os.environ["RISK_MODEL_PATH"])
            if os.getenv("RISK_MODEL_PATH")
            else DEFAULT_RISK_MODEL_PATH,
        )

    def validate(self) -> None:
        if self.database_url is not None:
            raise RuntimeError(
                "DATABASE_URL is set, but the AI service must never connect to a "
                "database. Remove it from the environment."
            )
