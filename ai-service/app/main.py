from fastapi import FastAPI, HTTPException, status
from pydantic import BaseModel, ConfigDict, Field

from app.config import Settings
from app.planning import PlanningError, generate_plan
from app.scoring import Answer, ScoringError, score_answers


class AnswerRequest(BaseModel):
    """One answer, as the C# backend stores and forwards it.

    ``questionId`` and ``label`` are accepted because the backend forwards the
    stored answer whole, and refusing them would make the caller strip fields
    for no reason. Scoring ignores them: the dimension and the value are the
    only things a score may depend on.
    """

    # Forwarded fields the scorer does not read are tolerated rather than
    # rejected, so adding one to the stored shape cannot break scoring.
    model_config = ConfigDict(extra="ignore")

    dimension: str
    value: int
    question_id: str | None = Field(default=None, alias="questionId")
    label: str | None = None


class ScoreRiskRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    answers: list[AnswerRequest]


class BreakdownEntry(BaseModel):
    """One dimension's detail, as POST /score-risk returned it.

    Only the ratio is read. The rest of the entry is accepted so the backend can
    forward a breakdown whole rather than picking it apart first.
    """

    model_config = ConfigDict(extra="ignore")

    ratio: float | None = None


class GeneratePlanRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    level: str
    mode: str

    # Optional: a plan can be built from level and mode alone. Supplying it is
    # what makes two plans at the same level differ according to what the two
    # people actually reported.
    breakdown: dict[str, BreakdownEntry] = Field(default_factory=dict)


def create_app() -> FastAPI:
    settings = Settings.from_env()
    settings.validate()

    app = FastAPI(title="WardlineAI AI Service")
    app.state.settings = settings

    @app.get("/health")
    def health() -> dict[str, str]:
        return {"status": "ok"}

    # Stateless: the answers arrive in the request and the score goes back in
    # the response. Nothing is read from or written to a database — the backend
    # owns persistence, and this service holds no credentials to do otherwise.
    @app.post("/score-risk")
    def score_risk(request: ScoreRiskRequest) -> dict[str, object]:
        try:
            result = score_answers(
                [Answer(dimension=a.dimension, value=a.value) for a in request.answers]
            )
        except ScoringError as error:
            # 422, not 400: the request was well-formed JSON the service simply
            # cannot score. The backend distinguishes this from being
            # unreachable — a rejected answer set will be rejected identically
            # on every retry, so there is nothing to retry.
            raise HTTPException(
                status_code=status.HTTP_422_UNPROCESSABLE_ENTITY, detail=str(error)
            ) from error

        return result.as_dict()

    # Stateless, like scoring: the assessment arrives in the request and the
    # plan goes back in the response. Nothing is written down here — the C#
    # backend persists the plan and its tasks as individual rows.
    @app.post("/generate-plan")
    def generate_plan_endpoint(request: GeneratePlanRequest) -> dict[str, object]:
        try:
            plan = generate_plan(
                level=request.level,
                mode=request.mode,
                breakdown={
                    dimension: entry.ratio for dimension, entry in request.breakdown.items()
                },
            )
        except PlanningError as error:
            # 422 for a request that cannot produce a plan — an unknown level or
            # mode. The backend falls back to its own safe task set rather than
            # showing an empty plan screen.
            raise HTTPException(
                status_code=status.HTTP_422_UNPROCESSABLE_ENTITY, detail=str(error)
            ) from error

        return plan.as_dict()

    return app


app = create_app()
