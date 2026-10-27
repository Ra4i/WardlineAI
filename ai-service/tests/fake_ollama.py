"""A stand-in for Ollama's native API, served through httpx.MockTransport.

It records every request the AI service sends, so a test can inspect the
outgoing prompt, history and options exactly as Ollama would receive them.
"""

import json

import httpx

from app.main import create_app


class FakeOllama:
    def __init__(
        self,
        *,
        stream_lines: list[dict[str, object]] | None = None,
        chat_status: int = 200,
        completion: str = "Резюме.",
        model_pulled: bool = True,
        unreachable: bool = False,
    ) -> None:
        self.stream_lines = (
            stream_lines
            if stream_lines is not None
            else [
                {"message": {"role": "assistant", "content": "Здравей"}, "done": False},
                {"message": {"role": "assistant", "content": ", как си?"}, "done": False},
                {"message": {"role": "assistant", "content": ""}, "done": True},
            ]
        )
        self.chat_status = chat_status
        self.completion = completion
        self.model_pulled = model_pulled
        self.unreachable = unreachable
        self.requests: list[httpx.Request] = []

    def handle(self, request: httpx.Request) -> httpx.Response:
        self.requests.append(request)

        if self.unreachable:
            raise httpx.ConnectError("Connection refused.", request=request)

        if request.url.path == "/api/show":
            return httpx.Response(200 if self.model_pulled else 404, json={})

        if request.url.path != "/api/chat":
            return httpx.Response(404, json={"error": "unknown route"})

        if self.chat_status != 200:
            return httpx.Response(self.chat_status, json={"error": "model not found"})

        body = json.loads(request.content)

        if body["stream"]:
            content = "".join(
                json.dumps(line, ensure_ascii=False) + "\n" for line in self.stream_lines
            )
            return httpx.Response(200, content=content.encode())

        return httpx.Response(
            200,
            json={
                "message": {"role": "assistant", "content": self.completion},
                "done": True,
                "prompt_eval_count": 100,
                "eval_count": 20,
            },
        )

    def chat_bodies(self) -> list[dict[str, object]]:
        return [json.loads(r.content) for r in self.requests if r.url.path == "/api/chat"]

    def last_chat_body(self) -> dict[str, object]:
        return self.chat_bodies()[-1]

    def build_app(self):
        return create_app(llm_transport=httpx.MockTransport(self.handle))
