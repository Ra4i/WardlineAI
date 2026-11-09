import os
import re
from dataclasses import dataclass
from pathlib import Path

from app.emotion_labels import DEFAULT_MODEL_PATH as DEFAULT_EMOTION_MODEL_PATH
from app.risk_predictor_labels import DEFAULT_MODEL_PATH as DEFAULT_RISK_MODEL_PATH

MINIMUM_API_KEY_LENGTH = 16

# Ollama parses keep_alive with Go's time.ParseDuration when it is a string, so
# every number needs a unit: "30m" and "-1s" are durations, "-1" is not. Getting
# it wrong is not a small mistake -- Ollama answers 400 to EVERY chat request,
# the backend treats that as the model being unavailable, and the whole chat
# quietly serves the reply bank. So it is checked at startup instead.
GO_DURATION = re.compile(r"^-?(?:\d+(?:\.\d+)?(?:ns|us|µs|ms|s|m|h))+$")

# BgGPT 3.0 (INSAIT), 4B, Q4_K_M: the file the GGUF repo itself recommends.
# The 12B variant is a drop-in upgrade; see README.md, "Local chat model".
DEFAULT_LLM_MODEL = "hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M"


def _env_str(name: str, default: str) -> str:
    return os.getenv(name, "").strip() or default


def _env_int(name: str, default: int) -> int:
    raw = os.getenv(name, "").strip()
    return int(raw) if raw else default


def _env_float(name: str, default: float) -> float:
    raw = os.getenv(name, "").strip()
    return float(raw) if raw else default


def _env_bool(name: str, default: bool) -> bool:
    raw = os.getenv(name, "").strip().lower()
    return raw in {"1", "true", "yes", "on"} if raw else default


@dataclass(frozen=True)
class Settings:
    """Runtime configuration, read once from the process environment."""

    environment: str
    database_url: str | None

    # Shared secret the backend sends as X-Api-Key on every request but /health.
    api_key: str

    emotion_model_path: Path

    risk_model_path: Path

    # The two crisis thresholds the emotion classifier decides on
    # (app/emotion_labels.decide_emotion). At or above the full threshold a
    # message is tagged crisis-risk and gets the 112 pointer and the crisis
    # override; between the two it keeps its best non-crisis tag and the chat
    # prompt gains one gentle check-in line; below the soft threshold nothing
    # changes. crisis-risk is never produced by argmax, only by these.
    #
    # The defaults were chosen on training/tuning_set.py, never on the
    # held-out evaluation sets: the full threshold is a step above the highest
    # crisis probability any ordinary question scored there, and the soft one
    # is the largest value that still caught every crisis message in it.
    emotion_crisis_full_threshold: float = 0.39
    emotion_crisis_soft_threshold: float = 0.12

    # The local LLM (Ollama) behind POST /chat and POST /summarize.
    llm_base_url: str = "http://ollama:11434"
    llm_chat_model: str = DEFAULT_LLM_MODEL
    llm_summary_model: str = DEFAULT_LLM_MODEL

    # Sent as options on every Ollama request. Ollama's own default context is
    # small, and when a prompt outgrows it Ollama silently drops the START of
    # the prompt — the system prompt and the oldest history — so num_ctx is
    # always set, and app/chat_prompts.fit_history trims history to fit it.
    llm_num_ctx: int = 8192
    llm_temperature: float = 0.4
    llm_num_predict: int = 350
    llm_keep_alive: str = "30m"

    # Threads llama.cpp runs the model on, sent as num_thread. 0 leaves the
    # choice to Ollama, which is right on a GPU and on a developer machine, and
    # is the default so nothing about the local setup changes.
    #
    # On a CPU-only server it is worth setting: Ollama counts the host's logical
    # CPUs, and on an 8-vCPU VPS that means eight threads fighting the backend,
    # Postgres and each other over the same cores, with hyperthread siblings
    # adding contention rather than throughput. Set it to the physical cores you
    # are willing to give the model (see .env.production.example).
    llm_num_thread: int = 0

    # A ~200-word Bulgarian summary needs more room than a chat reply, and a
    # factual summary wants less randomness.
    llm_summary_num_predict: int = 512
    llm_summary_temperature: float = 0.2

    # Asked for in the prompt and enforced on the result, so the summary the
    # backend stores (and sends back with every turn) cannot grow unbounded.
    llm_summary_max_words: int = 200

    # Conservative characters-per-token for budgeting. Measured on
    # BgGPT-Gemma-3-4B (Q4_K_M) through Ollama: 3.0 for Bulgarian, 4.5 for
    # English. 2.5 overestimates either, so the prompt always fits.
    llm_chars_per_token: float = 2.5

    # Tokens kept free for the chat template's own markup and rounding.
    llm_context_margin_tokens: int = 256

    llm_connect_timeout_seconds: float = 5.0

    # Per read, not per request: a cold model load can take a while before the
    # first byte. The backend owns the first-token deadline for a chat turn.
    llm_read_timeout_seconds: float = 120.0

    # On startup: check Ollama is reachable and the model is pulled, then load
    # the model once so the first real chat is not a cold start. Off in tests.
    llm_startup_check: bool = True
    llm_startup_attempts: int = 5
    llm_startup_retry_seconds: float = 3.0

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
            emotion_crisis_full_threshold=_env_float(
                "EMOTION_CRISIS_FULL_THRESHOLD", cls.emotion_crisis_full_threshold
            ),
            emotion_crisis_soft_threshold=_env_float(
                "EMOTION_CRISIS_SOFT_THRESHOLD", cls.emotion_crisis_soft_threshold
            ),
            llm_base_url=_env_str("LLM_BASE_URL", cls.llm_base_url),
            llm_chat_model=_env_str("LLM_CHAT_MODEL", cls.llm_chat_model),
            llm_summary_model=_env_str("LLM_SUMMARY_MODEL", cls.llm_summary_model),
            llm_num_ctx=_env_int("LLM_NUM_CTX", cls.llm_num_ctx),
            llm_temperature=_env_float("LLM_TEMPERATURE", cls.llm_temperature),
            llm_num_predict=_env_int("LLM_NUM_PREDICT", cls.llm_num_predict),
            llm_keep_alive=_env_str("LLM_KEEP_ALIVE", cls.llm_keep_alive),
            llm_num_thread=_env_int("LLM_NUM_THREAD", cls.llm_num_thread),
            llm_summary_num_predict=_env_int(
                "LLM_SUMMARY_NUM_PREDICT", cls.llm_summary_num_predict
            ),
            llm_summary_temperature=_env_float(
                "LLM_SUMMARY_TEMPERATURE", cls.llm_summary_temperature
            ),
            llm_summary_max_words=_env_int("LLM_SUMMARY_MAX_WORDS", cls.llm_summary_max_words),
            llm_chars_per_token=_env_float("LLM_CHARS_PER_TOKEN", cls.llm_chars_per_token),
            llm_context_margin_tokens=_env_int(
                "LLM_CONTEXT_MARGIN_TOKENS", cls.llm_context_margin_tokens
            ),
            llm_connect_timeout_seconds=_env_float(
                "LLM_CONNECT_TIMEOUT_SECONDS", cls.llm_connect_timeout_seconds
            ),
            llm_read_timeout_seconds=_env_float(
                "LLM_READ_TIMEOUT_SECONDS", cls.llm_read_timeout_seconds
            ),
            llm_startup_check=_env_bool("LLM_STARTUP_CHECK", cls.llm_startup_check),
            llm_startup_attempts=_env_int("LLM_STARTUP_ATTEMPTS", cls.llm_startup_attempts),
            llm_startup_retry_seconds=_env_float(
                "LLM_STARTUP_RETRY_SECONDS", cls.llm_startup_retry_seconds
            ),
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

        reply_room = max(self.llm_num_predict, self.llm_summary_num_predict)

        if self.llm_num_ctx <= reply_room + self.llm_context_margin_tokens:
            raise RuntimeError(
                f"LLM_NUM_CTX ({self.llm_num_ctx}) leaves no room for a prompt once "
                f"{reply_room} reply tokens and a {self.llm_context_margin_tokens}-token "
                "margin are set aside. Raise LLM_NUM_CTX or lower LLM_NUM_PREDICT."
            )

        if self.llm_chars_per_token <= 0:
            raise RuntimeError("LLM_CHARS_PER_TOKEN must be greater than zero.")

        if not GO_DURATION.fullmatch(self.llm_keep_alive):
            raise RuntimeError(
                f'LLM_KEEP_ALIVE ("{self.llm_keep_alive}") is not a duration Ollama '
                "can read. It needs a unit: 30m, 2h, or -1s, which means never "
                'unload the model. A bare "-1" is refused by Ollama on every '
                "single request, which would silently turn the whole chat into "
                "the reply bank."
            )

        if self.llm_num_thread < 0:
            raise RuntimeError(
                f"LLM_NUM_THREAD ({self.llm_num_thread}) must be zero or more. "
                "Zero leaves the thread count to Ollama."
            )
