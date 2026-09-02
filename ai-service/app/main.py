from fastapi import FastAPI

from app.config import Settings


def create_app() -> FastAPI:
    settings = Settings.from_env()
    settings.validate()

    app = FastAPI(title="WardlineAI AI Service")
    app.state.settings = settings

    @app.get("/health")
    def health() -> dict[str, str]:
        return {"status": "ok"}

    return app


app = create_app()
