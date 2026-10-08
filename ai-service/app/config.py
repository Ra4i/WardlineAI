import os
from dataclasses import dataclass
from pathlib import Path

from app.emotion_labels import DEFAULT_MODEL_PATH as DEFAULT_EMOTION_MODEL_PATH
from app.risk_predictor_labels import DEFAULT_MODEL_PATH as DEFAULT_RISK_MODEL_PATH

MINIMUM_API_KEY_LENGTH = 16


@dataclass(frozen=True)
class Settings:
    """Runtime configuration, read once from the process environment."""

    environment: str
    database_url: str | None

    # Shared secret the backend sends as X-Api-Key on every request but /health.
    api_key: str

    emotion_model_path: Path

    risk_model_path: Path

    @classmethod
    def from_env(cls) -> "Settings":
        return cls(
            environment=os.getenv("WARDLINE_ENV", "development"),
            database_url=os.getenv("DATABASE_URL") or None,
            api_key=os.getenv("AI_SERVICE_API_KEY", "").strip(),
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

        if len(self.api_key) < MINIMUM_API_KEY_LENGTH:
            raise RuntimeError(
                f"AI_SERVICE_API_KEY is missing or shorter than {MINIMUM_API_KEY_LENGTH} "
                "characters. The service refuses to start without a shared secret, because "
                "every route except /health requires it. Generate one with "
                "`openssl rand -hex 32` (bash) or, in PowerShell, "
                "`$b = New-Object byte[] 32; "
                "[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); "
                "-join ($b | ForEach-Object { $_.ToString('x2') })`, "
                "and set the same value as AI_SERVICE_API_KEY for the backend."
            )
