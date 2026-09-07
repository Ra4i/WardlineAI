from datetime import date

from fastapi import FastAPI, HTTPException, status
from pydantic import BaseModel, ConfigDict, Field

from app.adaptation import AdaptationError, CompletionRecord, adapt_tasks
from app.config import Settings
from app.insights import DiaryEntry, analyze_diary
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


class CompletionRecordRequest(BaseModel):
    """One task the user was given, and what became of it.

    The backend sends these oldest first, and sends only tasks whose day has
    passed — a plan's unstarted days are not misses. ``templateId`` and ``tag``
    are optional because a task row created before this feature existed carries
    neither; the record still counts toward the completion rate without them.
    """

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    completed: bool
    template_id: str | None = Field(default=None, alias="templateId")
    tag: str | None = None


class AdaptTasksRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    level: str
    mode: str

    # Empty is a real case, not a broken request: a plan whose tasks are all
    # still ahead of its owner has nothing to adapt on yet, and gets new
    # material at the gentlest effort rather than an error.
    history: list[CompletionRecordRequest] = Field(default_factory=list)

    # Optional override of the level's batch size, for a caller that wants a
    # single task rather than the usual few.
    count: int | None = None

    # EXTENSION POINT: diary-informed adaptation, wired after TASK-014/015.
    # Accepted and ignored, so the backend can begin sending it before this
    # service reads it — see DiarySignal in app/adaptation.py. extra="ignore"
    # would tolerate it anyway; naming it here is what makes the seam findable.
    diary: dict[str, object] | None = None


class DiaryEntryRequest(BaseModel):
    """One diary entry, as the C# backend stores and forwards it.

    ``entryId``, ``note`` and the timestamps are tolerated rather than rejected,
    because the backend forwards rows it already has rather than picking them
    apart first. Nothing here reads them, and the note in particular is never
    analysed: the diary's free-text half is the person's own and the patterns
    are built on the tags beside it — see DiaryTags in the backend.
    """

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    mood: int
    craving: int
    used_today: bool = Field(alias="usedToday")

    # Empty is ordinary: someone can record a day without naming what set it off.
    triggers: list[str] = Field(default_factory=list)
    what_helped: list[str] = Field(default_factory=list, alias="whatHelped")


class AnalyzeDiaryRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    # Empty is a real case rather than a broken request: a fresh account has no
    # diary, and the answer is "not enough data yet" rather than an error.
    entries: list[DiaryEntryRequest] = Field(default_factory=list)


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

    # Stateless, like the other two. The completion history arrives in the
    # request and the next batch goes back in the response: nothing is read
    # from or written to a database, and this service has no idea whose history
    # it just looked at. The C# backend owns the rows and appends what comes
    # back to the active plan.
    @app.post("/adapt-tasks")
    def adapt_tasks_endpoint(request: AdaptTasksRequest) -> dict[str, object]:
        try:
            adaptation = adapt_tasks(
                history=[
                    CompletionRecord(
                        completed=record.completed,
                        template_id=record.template_id,
                        tag=record.tag,
                    )
                    for record in request.history
                ],
                level=request.level,
                mode=request.mode,
                count=request.count,
            )
        except AdaptationError as error:
            # 422 for a request that cannot produce a batch — an unknown level
            # or mode. The backend leaves the plan as it is rather than
            # appending anything; a plan that did not grow tonight is a far
            # smaller problem than one that grew wrongly.
            raise HTTPException(
                status_code=status.HTTP_422_UNPROCESSABLE_ENTITY, detail=str(error)
            ) from error

        return adaptation.as_dict()

    # Stateless, like the other three. The entries arrive in the request and the
    # insights go back in the response: this service never reads a diary from a
    # database, holds no credentials to do so, and has no idea whose fortnight
    # it just looked at. The C# backend gathers the rows and stores what comes
    # back with a generated-at timestamp.
    #
    # There is no failure path worth a 422 here. Every batch is analysable —
    # a batch too small to say anything about is answered with "not enough data
    # yet", which is a result rather than an error, and the client shows it as
    # one.
    @app.post("/analyze-diary")
    def analyze_diary_endpoint(request: AnalyzeDiaryRequest) -> dict[str, object]:
        analysis = analyze_diary(
            [
                DiaryEntry(
                    entry_date=entry.entry_date,
                    mood=entry.mood,
                    craving=entry.craving,
                    used_today=entry.used_today,
                    triggers=tuple(entry.triggers),
                    what_helped=tuple(entry.what_helped),
                )
                for entry in request.entries
            ]
        )

        return analysis.as_dict()

    return app


app = create_app()
