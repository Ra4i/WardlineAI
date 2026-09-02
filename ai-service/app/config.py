import os
from dataclasses import dataclass


@dataclass(frozen=True)
class Settings:
    """Runtime configuration, read once from the process environment."""

    environment: str
    # The AI service is stateless and owns no data: the backend is the only
    # part that talks to PostgreSQL. This is here purely so a misconfigured
    # deployment that hands us a connection string fails loudly at startup.
    database_url: str | None

    @classmethod
    def from_env(cls) -> "Settings":
        return cls(
            environment=os.getenv("WARDLINE_ENV", "development"),
            database_url=os.getenv("DATABASE_URL") or None,
        )

    def validate(self) -> None:
        if self.database_url is not None:
            raise RuntimeError(
                "DATABASE_URL is set, but the AI service must never connect to a "
                "database. Remove it from the environment."
            )
