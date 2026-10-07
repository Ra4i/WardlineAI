from datetime import date

from fastapi import FastAPI, HTTPException, status
from pydantic import BaseModel, ConfigDict, Field

from app.config import Settings
from app.emotion_classifier import EmotionClassifier
from app.risk_prediction import ChatSignal, DiarySignal, TaskSignal, predict_risk
from app.risk_predictor import RiskPredictor
from app.risk_predictor_labels import MAXIMUM_DIARY_DAYS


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

    app.state.emotion_classifier = EmotionClassifier(model_path=settings.emotion_model_path)

    app.state.risk_predictor = RiskPredictor(model_path=settings.risk_model_path)

    @app.get("/health")
    def health() -> dict[str, str]:
        return {"status": "ok"}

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
