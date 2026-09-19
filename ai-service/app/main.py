from datetime import date

from fastapi import FastAPI, HTTPException, status
from pydantic import BaseModel, ConfigDict, Field

from app.adaptation import AdaptationError, CompletionRecord, adapt_tasks
from app.chat_flow import ChatFlowError, advance
from app.config import Settings
from app.emotion_classifier import EmotionClassifier
from app.insights import DiaryEntry, analyze_diary
from app.planning import PlanningError, generate_plan
from app.risk_prediction import ChatSignal, DiarySignal, TaskSignal, predict_risk
from app.risk_predictor import RiskPredictor
from app.risk_predictor_labels import MAXIMUM_DIARY_DAYS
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


class PredictRiskDiaryEntryRequest(BaseModel):
    """One diary entry's contribution to a risk forecast.

    Deliberately thinner than ``DiaryEntryRequest``: mood, whether the day was
    used, and what helped play no part in a prediction, so the backend is not
    asked to forward them here. ``entryId``, the timestamps and anything else
    a stored row carries are tolerated rather than rejected, on the same
    principle as every other request in this file that reads a forwarded row.
    """

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    craving: int
    triggers: list[str] = Field(default_factory=list)


class PredictRiskChatSignalRequest(BaseModel):
    """One chat turn's emotion tag, as TASK-019 attaches it to a stored message."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    emotion_tag: str = Field(alias="emotionTag")


class PredictRiskTaskSignalRequest(BaseModel):
    """Whether one planned task was completed, on the day it was due."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    completed: bool


class PredictRiskRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    # All three default to empty: a bundle with none of one source is not a
    # broken request, it is what a fresh account or a person who never opens
    # chat looks like. predict_risk answers "not enough data" itself when the
    # diary half in particular is too thin to forecast from.
    diary: list[PredictRiskDiaryEntryRequest] = Field(default_factory=list)
    chat: list[PredictRiskChatSignalRequest] = Field(default_factory=list)
    tasks: list[PredictRiskTaskSignalRequest] = Field(default_factory=list)


class PredictRiskMlDiaryEntryRequest(BaseModel):
    """One diary entry's contribution to the trained risk predictor.

    Wider than PredictRiskDiaryEntryRequest: the trained model reads mood and
    used-today alongside craving (see app/risk_predictor_labels.build_features),
    where the rule-based predictor above reads craving alone. ``entryId``, the
    timestamps, triggers and anything else a stored row carries are tolerated
    rather than rejected, on the same principle as every other request in this
    file that reads a forwarded row.
    """

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    mood: int
    craving: int
    used_today: bool = Field(alias="usedToday")


class PredictRiskMlChatSignalRequest(BaseModel):
    """One chat turn's emotion tag, as TASK-019 attaches it to a stored message."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    emotion_tag: str = Field(alias="emotionTag")


class PredictRiskMlTaskSignalRequest(BaseModel):
    """Whether one planned task was completed, on the day it was due."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entry_date: date = Field(alias="entryDate")
    completed: bool


class PredictRiskMlRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    # All three default to empty, the same reasoning as PredictRiskRequest:
    # a bundle with none of one source is not a broken request. The trained
    # predictor answers "not enough data" itself when the diary half in
    # particular is too thin to score from.
    diary: list[PredictRiskMlDiaryEntryRequest] = Field(default_factory=list)
    chat: list[PredictRiskMlChatSignalRequest] = Field(default_factory=list)
    tasks: list[PredictRiskMlTaskSignalRequest] = Field(default_factory=list)


class ClassifyEmotionRequest(BaseModel):
    """The one message POST /classify-emotion tags."""

    model_config = ConfigDict(extra="ignore")

    message: str


class ChatTurnRequest(BaseModel):
    """One turn of the guided companion chat, as the C# backend sends it.

    Wire fields are snake_case, unlike every other endpoint here — a
    deliberate exception. This contract exists solely between this service
    and AiServiceClient, so there is no established camelCase convention to
    match, and a model used directly as a route's body parameter (rather
    than nested inside another) triggers a spurious pydantic warning the
    moment any of its own fields carries a JSON alias. Snake_case fields
    with no alias avoid that entirely.

    Exactly what the backend does with current_node_id is its own concern —
    it is the value this service handed back as next_node_id on the
    previous turn, round-tripped through Conversation storage — this
    service only ever reads it back.
    """

    model_config = ConfigDict(extra="ignore")

    persona: str
    current_node_id: str | None = None
    option_id: str | None = None
    free_text: str | None = None


def create_app() -> FastAPI:
    settings = Settings.from_env()
    settings.validate()

    app = FastAPI(title="WardlineAI AI Service")
    app.state.settings = settings

    # Loaded once, here, rather than on first request: an untrained or
    # missing artifact must crash app startup immediately — see
    # EmotionClassifier and training/train_emotion_classifier.py — not fail
    # invisibly on whichever request happens to arrive first.
    app.state.emotion_classifier = EmotionClassifier(model_path=settings.emotion_model_path)

    # Same reasoning as the emotion classifier just above: an untrained or
    # missing artifact must crash app startup immediately — see RiskPredictor
    # and training/train_risk_predictor.py — not fail invisibly on whichever
    # request happens to arrive first.
    app.state.risk_predictor = RiskPredictor(model_path=settings.risk_model_path)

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

    # Stateless, like every other endpoint here: three trailing signal windows
    # arrive in the request and the forecasts go back in the response. Nothing
    # is read from or written to a database, and this service has no idea
    # whose diary, chat or plan it just looked at — the C# backend gathers the
    # rows on a nightly schedule, never inline with a live chat turn or a
    # diary save, and stores whatever comes back.
    #
    # No failure path worth a 422 here, for the same reason as /analyze-diary:
    # a bundle too thin to forecast from is answered with "not enough data
    # yet", which is a result rather than an error, and the client shows it as
    # one.
    @app.post("/predict-risk")
    def predict_risk_endpoint(request: PredictRiskRequest) -> dict[str, object]:
        prediction = predict_risk(
            diary=[
                DiarySignal(
                    entry_date=entry.entry_date,
                    craving=entry.craving,
                    triggers=tuple(entry.triggers),
                )
                for entry in request.diary
            ],
            chat=[
                ChatSignal(entry_date=signal.entry_date, emotion_tag=signal.emotion_tag)
                for signal in request.chat
            ],
            tasks=[
                TaskSignal(entry_date=signal.entry_date, completed=signal.completed)
                for signal in request.tasks
            ],
        )

        return prediction.as_dict()

    # Pure ML inference, the same statelessness as /classify-emotion below:
    # nothing is read from or written to a database, and no external model is
    # ever called — the category comes from the artifact loaded once at
    # startup. See app/risk_predictor.py and training/train_risk_predictor.py.
    #
    # A separate route from /predict-risk above rather than a replacement for
    # it: that endpoint's rule-based correlation is still what the C# backend's
    # scheduled job calls today, and this trained model is not wired into it
    # yet — see training/train_risk_predictor.py's module docstring and
    # ai-service/README.md's Model Limitations section for why that wiring is
    # deliberately a separate, later step.
    #
    # No failure path worth a 422 here, for the same reason as /predict-risk:
    # a bundle too thin to score from is answered with "not_enough_data",
    # which is a result rather than an error, and the client shows it as one
    # rather than a low-confidence guess dressed up as a fact.
    @app.post("/predict-risk-ml")
    def predict_risk_ml_endpoint(request: PredictRiskMlRequest) -> dict[str, object]:
        ordered_diary = sorted(request.diary, key=lambda entry: entry.entry_date)
        ordered_diary = ordered_diary[-MAXIMUM_DIARY_DAYS:]
        ordered_chat = sorted(request.chat, key=lambda signal: signal.entry_date)
        ordered_tasks = sorted(request.tasks, key=lambda signal: signal.entry_date)

        assessment = app.state.risk_predictor.assess(
            craving=[entry.craving for entry in ordered_diary],
            mood=[entry.mood for entry in ordered_diary],
            used_today=[entry.used_today for entry in ordered_diary],
            emotion_tags=[signal.emotion_tag for signal in ordered_chat],
            completed=[signal.completed for signal in ordered_tasks],
        )

        return assessment.as_dict()

    # Stateless, like every other endpoint here: the conversation's current
    # node arrives in the request and the next turn goes back in the
    # response. Nothing is read from or written to a database — the C#
    # backend owns the Conversation/Message rows and round-trips
    # current_node_id between turns.
    #
    # No external model is ever called here: the reply is a lookup into
    # app/chat_flow's data-driven graph, which is the whole of what makes
    # this endpoint safe for an anonymous mental-health app to run — nothing
    # a user says leaves this process.
    @app.post("/chat")
    def chat_endpoint(request: ChatTurnRequest) -> dict[str, object]:
        try:
            turn = advance(
                persona=request.persona,
                current_node_id=request.current_node_id,
                option_id=request.option_id,
                free_text=request.free_text,
            )
        except ChatFlowError as error:
            # 422 for a request this engine cannot honour — an unsupported
            # persona, at present. Identical on every retry, so there is
            # nothing for the backend to gain by trying again.
            raise HTTPException(
                status_code=status.HTTP_422_UNPROCESSABLE_ENTITY, detail=str(error)
            ) from error

        return turn.as_dict()

    # Pure ML inference, the same statelessness as every endpoint above:
    # nothing is read from or written to a database, and no external model is
    # ever called — the tag comes from the artifact loaded once at startup.
    # See app/emotion_classifier.py and training/train_emotion_classifier.py.
    @app.post("/classify-emotion")
    def classify_emotion_endpoint(request: ClassifyEmotionRequest) -> dict[str, object]:
        if not request.message.strip():
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail="message must not be empty.",
            )

        result = app.state.emotion_classifier.classify(request.message)

        return result.as_dict()

    return app


app = create_app()
