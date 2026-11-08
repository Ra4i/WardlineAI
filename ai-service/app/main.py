import asyncio
import json
import logging
import secrets
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from datetime import date
from typing import Literal

import httpx
from fastapi import FastAPI, HTTPException, Request, status
from fastapi.responses import JSONResponse, StreamingResponse
from pydantic import BaseModel, ConfigDict, Field, field_validator

from app.chat_prompts import (
    DiaryWeek,
    UserContext,
    build_chat_system_prompt,
    build_summary_messages,
    cap_words,
    estimate_tokens,
    fit_history,
    soft_check_in_message,
    summary_problem,
)
from app.config import Settings
from app.emotion_classifier import EmotionClassifier
from app.emotion_labels import EMOTION_TAGS
from app.ollama_client import OllamaClient, OllamaStreamError, OllamaUnavailable
from app.risk_prediction import ChatSignal, DiarySignal, TaskSignal, predict_risk
from app.risk_predictor import RiskPredictor
from app.risk_predictor_labels import MAXIMUM_DIARY_DAYS

logger = logging.getLogger("wardline.ai")

# Request-size guards for the chat routes. The backend already sends a bounded
# window; these only stop a malformed caller from building a huge prompt.
MAX_CHAT_MESSAGES = 200
MAX_MESSAGE_CHARS = 20_000
MAX_CONTEXT_ITEMS = 10
MAX_SUMMARY_CHARS = 10_000

NDJSON_MEDIA_TYPE = "application/x-ndjson"

# What the startup warm-up "says"; the one-token reply is discarded.
WARM_UP_MESSAGE = "Здравей"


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


class ChatMessageRequest(BaseModel):
    model_config = ConfigDict(extra="ignore")

    role: Literal["user", "assistant"]
    content: str = Field(max_length=MAX_MESSAGE_CHARS)


class DiaryWeekRequest(BaseModel):
    """Aggregates only: the backend never forwards a diary entry's free text."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    entries: int = Field(ge=0)
    average_mood: float | None = Field(default=None, alias="averageMood")
    average_craving: float | None = Field(default=None, alias="averageCraving")
    days_used: int | None = Field(default=None, alias="daysUsed", ge=0)
    top_triggers: list[str] | None = Field(
        default=None, alias="topTriggers", max_length=MAX_CONTEXT_ITEMS
    )


class UserContextRequest(BaseModel):
    """What the backend knows about the user. Every field may be null, which
    means "not available yet" and is left out of the prompt."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    mode: Literal["problem", "parent", "friend"] | None = None
    risk_level: Literal["low", "moderate", "high"] | None = Field(default=None, alias="riskLevel")
    pending_tasks_today: list[str] | None = Field(
        default=None, alias="pendingTasksToday", max_length=MAX_CONTEXT_ITEMS
    )
    diary_week: DiaryWeekRequest | None = Field(default=None, alias="diaryWeek")
    insights: list[str] | None = Field(default=None, max_length=MAX_CONTEXT_ITEMS)
    emotion_trend: list[str] | None = Field(
        default=None, alias="emotionTrend", max_length=MAX_CHAT_MESSAGES
    )
    streak_days: int | None = Field(default=None, alias="streakDays", ge=0)
    risk_prediction: Literal["stable", "elevated_risk", "high_risk"] | None = Field(
        default=None, alias="riskPrediction"
    )

    def to_context(self) -> UserContext:
        week = self.diary_week

        return UserContext(
            mode=self.mode,
            risk_level=self.risk_level,
            pending_tasks_today=_tuple_or_none(self.pending_tasks_today),
            diary_week=None
            if week is None
            else DiaryWeek(
                entries=week.entries,
                average_mood=week.average_mood,
                average_craving=week.average_craving,
                days_used=week.days_used,
                top_triggers=_tuple_or_none(week.top_triggers),
            ),
            insights=_tuple_or_none(self.insights),
            emotion_trend=_tuple_or_none(self.emotion_trend),
            streak_days=self.streak_days,
            risk_prediction=self.risk_prediction,
        )


class ChatRequest(BaseModel):
    """One chat turn. ``messages`` is the backend's window of the conversation,
    oldest first, ending with the user's new message."""

    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    emotion_tag: str | None = Field(default=None, alias="emotionTag")
    # True when the classifier put this turn in the soft crisis tier: not
    # enough for the crisis response, too much to ignore. It adds one gentle
    # check-in line to the system prompt and nothing else — no 112 pointer and
    # no override, which stay with the full tier and CrisisKeywords.
    soft_crisis: bool = Field(default=False, alias="softCrisis")
    summary: str | None = Field(default=None, max_length=MAX_SUMMARY_CHARS)
    context: UserContextRequest | None = None
    messages: list[ChatMessageRequest] = Field(min_length=1, max_length=MAX_CHAT_MESSAGES)

    @field_validator("emotion_tag")
    @classmethod
    def _known_emotion_tag(cls, value: str | None) -> str | None:
        if value is not None and value not in EMOTION_TAGS:
            raise ValueError(f"emotionTag must be one of {', '.join(EMOTION_TAGS)}.")

        return value

    @field_validator("messages")
    @classmethod
    def _ends_with_the_user(cls, value: list[ChatMessageRequest]) -> list[ChatMessageRequest]:
        if value[-1].role != "user":
            raise ValueError("messages must end with the user's message.")

        return value


class SummarizeRequest(BaseModel):
    model_config = ConfigDict(extra="ignore", populate_by_name=True)

    previous_summary: str | None = Field(
        default=None, alias="previousSummary", max_length=MAX_SUMMARY_CHARS
    )
    messages: list[ChatMessageRequest] = Field(min_length=1, max_length=MAX_CHAT_MESSAGES)


def _tuple_or_none(values: list[str] | None) -> tuple[str, ...] | None:
    return tuple(values) if values else None


def _ndjson(payload: dict[str, object]) -> bytes:
    return (json.dumps(payload, ensure_ascii=False) + "\n").encode()


def create_app(llm_transport: httpx.AsyncBaseTransport | None = None) -> FastAPI:
    """``llm_transport`` replaces the network under the Ollama client (tests
    pass an httpx.MockTransport); production leaves it None."""
    settings = Settings.from_env()
    settings.validate()

    logging.basicConfig(level=logging.INFO, format="%(levelname)s:     %(name)s - %(message)s")

    llm = OllamaClient(settings, transport=llm_transport)

    @asynccontextmanager
    async def lifespan(_: FastAPI) -> AsyncIterator[None]:
        # In the background: a model load can take a minute on a CPU, and
        # /health must answer long before that.
        startup = (
            asyncio.create_task(_check_and_warm_up(llm, settings))
            if settings.llm_startup_check
            else None
        )

        yield

        if startup is not None:
            startup.cancel()

        await llm.aclose()

    # The generated docs and schema are routes too, and /health is the only one
    # that may be open, so they are switched off rather than left unauthenticated.
    app = FastAPI(
        title="WardlineAI AI Service",
        docs_url=None,
        redoc_url=None,
        openapi_url=None,
        lifespan=lifespan,
    )
    app.state.settings = settings
    app.state.llm = llm

    expected_key = settings.api_key.encode()

    # Middleware rather than a route dependency: it runs before the request body
    # is parsed, so an unauthenticated caller gets a 401 whatever it sends, and
    # no route can be added later without being covered. /health is the one
    # exception.
    @app.middleware("http")
    async def require_api_key(request: Request, call_next):
        if request.url.path != "/health":
            provided = request.headers.get("x-api-key")

            # Compared as bytes: compare_digest raises on a non-ASCII str.
            if provided is None or not secrets.compare_digest(provided.encode(), expected_key):
                return JSONResponse(
                    status_code=status.HTTP_401_UNAUTHORIZED,
                    content={"detail": "A valid X-Api-Key header is required."},
                )

        return await call_next(request)

    app.state.emotion_classifier = EmotionClassifier(
        model_path=settings.emotion_model_path,
        full_threshold=settings.emotion_crisis_full_threshold,
        soft_threshold=settings.emotion_crisis_soft_threshold,
    )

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

    @app.post("/chat", response_model=None)
    async def chat_endpoint(request: ChatRequest) -> StreamingResponse | JSONResponse:
        """Streams one reply as NDJSON: ``{"delta": ...}`` lines, then
        ``{"done": true}``, or ``{"error": ...}`` if the stream breaks. A 503
        before any line means nothing was generated; the backend then answers
        from its reply bank."""
        context = request.context.to_context() if request.context else None
        system_prompt = build_chat_system_prompt(
            context=context,
            summary=request.summary,
            emotion_tag=request.emotion_tag,
        )

        # Appended after the history, so the cached prefix is untouched. Its
        # tokens still have to fit, so it is counted against the budget here.
        check_in = soft_check_in_message(context) if request.soft_crisis else None
        budgeted_prompt = (
            system_prompt if check_in is None else system_prompt + "\n\n" + check_in["content"]
        )

        history = fit_history(
            budgeted_prompt,
            [{"role": m.role, "content": m.content} for m in request.messages],
            num_ctx=settings.llm_num_ctx,
            reply_tokens=settings.llm_num_predict,
            margin_tokens=settings.llm_context_margin_tokens,
            chars_per_token=settings.llm_chars_per_token,
        )

        if len(history) < len(request.messages):
            logger.info(
                "Chat history trimmed from %d to %d messages to fit num_ctx=%d.",
                len(request.messages),
                len(history),
                settings.llm_num_ctx,
            )

        try:
            messages = [{"role": "system", "content": system_prompt}, *history]

            # Last, after the history: see soft_check_in_message.
            if check_in is not None:
                messages.append(check_in)

            response = await llm.open_chat_stream(settings.llm_chat_model, messages)
        except OllamaUnavailable as error:
            logger.warning("Chat model %s unavailable: %s.", settings.llm_chat_model, error.reason)

            return JSONResponse(
                status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
                content={"detail": "The chat model is unavailable."},
            )

        return StreamingResponse(
            _stream_reply(llm, response, settings), media_type=NDJSON_MEDIA_TYPE
        )

    @app.post("/summarize")
    async def summarize_endpoint(request: SummarizeRequest) -> dict[str, str]:
        """Folds ``messages`` into ``previousSummary`` and returns the new
        summary (at most ``LLM_SUMMARY_MAX_WORDS`` words). A reply that is not
        a summary (``summary_problem``) is a 502, never a summary."""
        messages = build_summary_messages(
            request.previous_summary,
            [{"role": m.role, "content": m.content} for m in request.messages],
            max_words=settings.llm_summary_max_words,
        )
        prompt_tokens = sum(
            estimate_tokens(message["content"], settings.llm_chars_per_token)
            for message in messages
        )
        budget = (
            settings.llm_num_ctx
            - settings.llm_summary_num_predict
            - settings.llm_context_margin_tokens
        )

        # Trimming here would silently drop facts the backend then marks as
        # summarized, so an oversized batch is refused instead.
        if prompt_tokens > budget:
            raise HTTPException(
                status_code=status.HTTP_413_REQUEST_ENTITY_TOO_LARGE,
                detail=f"About {prompt_tokens} prompt tokens; at most {budget} fit num_ctx.",
            )

        try:
            result = await llm.complete(
                settings.llm_summary_model,
                messages,
                num_predict=settings.llm_summary_num_predict,
                temperature=settings.llm_summary_temperature,
            )
        except OllamaUnavailable as error:
            logger.warning(
                "Summary model %s unavailable: %s.", settings.llm_summary_model, error.reason
            )

            raise HTTPException(
                status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
                detail="The summary model is unavailable.",
            ) from error
        except OllamaStreamError as error:
            logger.warning("The summary model returned an unusable reply.")

            raise HTTPException(
                status_code=status.HTTP_502_BAD_GATEWAY,
                detail="The summary model returned an unusable reply.",
            ) from error

        # A refusal leaves the backend's SummaryUpTo where it was, so the
        # messages stay in the chat prompt until a usable summary covers them.
        problem = summary_problem(result.delta)

        if problem is not None:
            logger.warning("The summary model's reply is not a usable summary (%s).", problem)

            raise HTTPException(
                status_code=status.HTTP_502_BAD_GATEWAY,
                detail=f"The summary model's reply is not a usable summary ({problem}).",
            )

        return {"summary": cap_words(result.delta, settings.llm_summary_max_words)}

    return app


async def _stream_reply(
    llm: OllamaClient, response: httpx.Response, settings: Settings
) -> AsyncIterator[bytes]:
    try:
        async for event in llm.chat_events(response):
            if event.delta:
                yield _ndjson({"delta": event.delta})

            if event.done:
                _warn_if_near_context_limit(event.prompt_tokens, settings)
                yield _ndjson({"done": True})
                return

        logger.warning("The chat stream ended without a done marker.")
        yield _ndjson({"error": "stream_ended"})
    except (httpx.HTTPError, OllamaStreamError) as error:
        logger.warning("The chat stream failed mid-reply (%s).", type(error).__name__)
        yield _ndjson({"error": "stream_failed"})
    finally:
        await response.aclose()


def _warn_if_near_context_limit(prompt_tokens: int | None, settings: Settings) -> None:
    # The real count, from Ollama: a prompt this close to num_ctx means the
    # chars-per-token estimate is too optimistic for what is being sent.
    if (
        prompt_tokens is not None
        and prompt_tokens + settings.llm_num_predict > settings.llm_num_ctx
    ):
        logger.warning(
            "Chat prompt used %d tokens; with num_predict=%d it exceeds num_ctx=%d. "
            "Lower LLM_CHARS_PER_TOKEN.",
            prompt_tokens,
            settings.llm_num_predict,
            settings.llm_num_ctx,
        )


async def _check_and_warm_up(llm: OllamaClient, settings: Settings) -> None:
    """Warns, never raises: without the model the backend's reply bank answers."""
    model = settings.llm_chat_model
    pull_hint = f"docker compose exec ollama ollama pull {model}"

    for attempt in range(1, settings.llm_startup_attempts + 1):
        model_status = await llm.model_status(model)

        if model_status.pulled:
            break

        if model_status.reachable:
            logger.warning(
                "Ollama at %s does not have the chat model %s. Pull it once with: %s. "
                "Until then the chat answers from the reply bank.",
                settings.llm_base_url,
                model,
                pull_hint,
            )
            return

        if attempt == settings.llm_startup_attempts:
            logger.warning(
                "Ollama is not reachable at %s (LLM_BASE_URL). The chat answers from the "
                "reply bank until it is.",
                settings.llm_base_url,
            )
            return

        await asyncio.sleep(settings.llm_startup_retry_seconds)

    try:
        await llm.warm_up(
            model,
            [
                {
                    "role": "system",
                    "content": build_chat_system_prompt(
                        context=None, summary=None, emotion_tag=None
                    ),
                },
                {"role": "user", "content": WARM_UP_MESSAGE},
            ],
        )
    except httpx.HTTPError as error:
        logger.warning("Could not load %s into memory (%s).", model, type(error).__name__)
        return

    logger.info("Chat model %s is loaded and ready.", model)


app = create_app()
