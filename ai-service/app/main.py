from datetime import date

from fastapi import FastAPI, HTTPException, status
from pydantic import BaseModel, ConfigDict, Field

from app.config import Settings
from app.emotion_classifier import EmotionClassifier
from app.insights import DiaryEntry, analyze_diary
from app.risk_prediction import ChatSignal, DiarySignal, TaskSignal, predict_risk
from app.risk_predictor import RiskPredictor
from app.risk_predictor_labels import MAXIMUM_DIARY_DAYS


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
