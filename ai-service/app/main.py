from fastapi import FastAPI

app = FastAPI(title="WardlineAI AI Service")


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}
