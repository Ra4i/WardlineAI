"""A thin client for Ollama's native API (POST /api/chat, NDJSON streaming).

Plain httpx, no SDK. Every chat request carries the same options from
Settings — num_ctx above all, because Ollama's default context is small and
it silently drops the start of a prompt that outgrows it.

Nothing here logs a message, a prompt or a reply: only model names, status
codes and token counts.
"""

import json
from collections.abc import AsyncIterator
from dataclasses import dataclass

import httpx

from app.config import Settings

# The warm-up only needs the model loaded and the prompt read, not a reply.
WARM_UP_NUM_PREDICT = 1


class OllamaUnavailable(Exception):
    """Nothing usable came back before the first token: Ollama is down, the
    model is not pulled, or the request was refused. ``reason`` is safe to log."""

    def __init__(self, reason: str) -> None:
        super().__init__(reason)
        self.reason = reason


class OllamaStreamError(Exception):
    """The stream broke or reported an error after it had started."""


@dataclass(frozen=True)
class ChatEvent:
    delta: str = ""
    done: bool = False
    prompt_tokens: int | None = None
    reply_tokens: int | None = None


@dataclass(frozen=True)
class ModelStatus:
    reachable: bool
    pulled: bool


class OllamaClient:
    def __init__(self, settings: Settings, transport: httpx.AsyncBaseTransport | None = None):
        self._settings = settings
        self._client = httpx.AsyncClient(
            base_url=settings.llm_base_url,
            transport=transport,
            timeout=httpx.Timeout(
                connect=settings.llm_connect_timeout_seconds,
                read=settings.llm_read_timeout_seconds,
                write=settings.llm_connect_timeout_seconds,
                pool=settings.llm_connect_timeout_seconds,
            ),
        )

    async def aclose(self) -> None:
        await self._client.aclose()

    def request_body(
        self,
        model: str,
        messages: list[dict[str, str]],
        *,
        stream: bool,
        num_predict: int,
        temperature: float,
    ) -> dict[str, object]:
        options: dict[str, object] = {
            "num_ctx": self._settings.llm_num_ctx,
            "temperature": temperature,
            "num_predict": num_predict,
        }

        # Only when it is set: an absent num_thread leaves Ollama's own choice
        # alone, and sending one would also change the options of every request
        # a GPU host makes, where the thread count is beside the point.
        if self._settings.llm_num_thread > 0:
            options["num_thread"] = self._settings.llm_num_thread

        return {
            "model": model,
            "messages": messages,
            "stream": stream,
            "keep_alive": self._settings.llm_keep_alive,
            "options": options,
        }

    async def open_chat_stream(self, model: str, messages: list[dict[str, str]]) -> httpx.Response:
        """Starts a streaming chat and returns the open response once Ollama
        has accepted it. The caller must close it (``aclose``)."""
        body = self.request_body(
            model,
            messages,
            stream=True,
            num_predict=self._settings.llm_num_predict,
            temperature=self._settings.llm_temperature,
        )
        request = self._client.build_request("POST", "/api/chat", json=body)

        try:
            response = await self._client.send(request, stream=True)
        except httpx.HTTPError as error:
            raise OllamaUnavailable(f"unreachable ({type(error).__name__})") from error

        if response.status_code != httpx.codes.OK:
            await response.aclose()
            raise OllamaUnavailable(_refusal_reason(response.status_code))

        return response

    async def chat_events(self, response: httpx.Response) -> AsyncIterator[ChatEvent]:
        async for line in response.aiter_lines():
            if not line.strip():
                continue

            try:
                payload = json.loads(line)
            except json.JSONDecodeError as error:
                raise OllamaStreamError("malformed stream line") from error

            if not isinstance(payload, dict):
                raise OllamaStreamError("unexpected stream line")

            if payload.get("error"):
                raise OllamaStreamError("Ollama reported an error mid-stream")

            message = payload.get("message")
            delta = message.get("content", "") if isinstance(message, dict) else ""

            if payload.get("done"):
                yield ChatEvent(
                    delta=delta or "",
                    done=True,
                    prompt_tokens=payload.get("prompt_eval_count"),
                    reply_tokens=payload.get("eval_count"),
                )
                return

            if delta:
                yield ChatEvent(delta=delta)

    async def complete(
        self,
        model: str,
        messages: list[dict[str, str]],
        *,
        num_predict: int,
        temperature: float,
    ) -> ChatEvent:
        """One non-streaming chat call; the whole reply comes back as one event."""
        body = self.request_body(
            model, messages, stream=False, num_predict=num_predict, temperature=temperature
        )

        try:
            response = await self._client.post("/api/chat", json=body)
        except httpx.HTTPError as error:
            raise OllamaUnavailable(f"unreachable ({type(error).__name__})") from error

        if response.status_code != httpx.codes.OK:
            raise OllamaUnavailable(_refusal_reason(response.status_code))

        try:
            payload = response.json()
            content = payload["message"]["content"]
        except (ValueError, KeyError, TypeError) as error:
            raise OllamaStreamError("malformed completion") from error

        return ChatEvent(
            delta=content if isinstance(content, str) else "",
            done=True,
            prompt_tokens=payload.get("prompt_eval_count"),
            reply_tokens=payload.get("eval_count"),
        )

    async def model_status(self, model: str) -> ModelStatus:
        try:
            response = await self._client.post("/api/show", json={"model": model})
        except httpx.HTTPError:
            return ModelStatus(reachable=False, pulled=False)

        return ModelStatus(reachable=True, pulled=response.status_code == httpx.codes.OK)

    async def warm_up(self, model: str, messages: list[dict[str, str]]) -> None:
        """Loads the model and evaluates ``messages`` once, so the first real
        chat neither waits for a cold load nor re-reads the shared start of
        the system prompt (Ollama caches an unchanged prompt prefix). The
        options must match a real chat's: a different num_ctx makes Ollama
        reload the model. One token is enough; the reply is discarded."""
        body = self.request_body(
            model,
            messages,
            stream=False,
            num_predict=WARM_UP_NUM_PREDICT,
            temperature=self._settings.llm_temperature,
        )
        response = await self._client.post("/api/chat", json=body)
        response.raise_for_status()


def _refusal_reason(status_code: int) -> str:
    if status_code == httpx.codes.NOT_FOUND:
        return "model not pulled (404)"

    return f"refused ({status_code})"
