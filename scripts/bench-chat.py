#!/usr/bin/env python3
"""Times ten real Bulgarian chat turns through the deployed chat hub.

Run it ON THE SERVER, after `docker compose up -d` reports everything healthy.
It is the measurement the CPU profile in .env.production.example is set from:
how long the first token takes, how long a whole reply takes, and how often the
model misses its deadline and the reply bank answers instead.

    python3 scripts/bench-chat.py

Nothing is installed to run this: the standard library only, on the python3
that Ubuntu 24.04 already has. It speaks to the public address over HTTPS and
WebSocket exactly as the Android app does -- POST /session for a token, then
POST /hubs/chat/negotiate, then a WebSocket carrying SignalR's JSON protocol --
so what it measures is the deployment, not a shortcut past it.

Each run opens a brand-new anonymous session, so the ten turns build one fresh
conversation from an empty history. That is deliberate: the prompt grows turn
by turn, and watching the first-token time grow with it is the point.

The ten turns are ordinary recovery-companion messages. None of them trips the
crisis or harm-information keywords, because those are answered from reviewed
fixed text WITHOUT calling the model at all, and a benchmark full of them would
measure nothing.

Locally, against a stack whose Caddy uses `tls internal`:

    python3 scripts/bench-chat.py --base-url https://localhost --insecure

Exit status is 0 when every turn was answered by the model inside the deadline,
and 1 when any turn fell back to the reply bank, errored, or timed out.
"""

from __future__ import annotations

import argparse
import base64
import json
import os
import re
import socket
import ssl
import statistics
import subprocess
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass, field
from pathlib import Path
from urllib.parse import urlsplit

REPO_ROOT = Path(__file__).resolve().parent.parent

# SignalR's record separator: every message on the wire ends with it.
RECORD_SEPARATOR = "\x1e"

# SignalR JSON protocol message types (the ones this script deals with).
INVOCATION = 1
STREAM_ITEM = 2
COMPLETION = 3
STREAM_INVOCATION = 4
PING = 6
CLOSE = 7

# Ten turns of an ordinary conversation, in order. They lengthen the history
# deliberately, and the last few arrive with a rolling summary already in the
# prompt.
TURNS = [
    "Здравей. Днес ми е тежко, но искам да пробвам да говоря за това.",
    "От три дни не спя добре и се будя уморен. Какво да направя вечер?",
    "Шефът ми се развика пред всички и оттогава ми се свива стомахът.",
    "Вчера почти се отказах от разходката, но все пак излязох за двайсет минути.",
    "Как да се справя със скуката вечер, когато съм сам вкъщи?",
    "Майка ми звъня и пак започна за работата. Не знам как да говоря с нея спокойно.",
    "Днес имах силно желание, но го изчаках и мина след половин час. Нормално ли е?",
    "Искам да си направя план за събота и неделя, за да не оставам без занимание.",
    "Понякога ми се струва, че напредъкът ми е малък. Как да го видя по-ясно?",
    "Благодаря ти. Какво да си кажа утре сутрин, за да започна деня по-добре?",
]

# What the backend logs when the model could not start a reply in time and the
# reply bank answered instead (Services/Chat/ChatTurnOrchestrator.cs).
FALLBACK_LOG = re.compile(
    r"The chat model could not answer \(([^)]*)\); replying from the reply bank\."
)
INTERRUPTED_LOG = re.compile(r"The chat model's reply broke off \(([^)]*)\)\.")


class BenchmarkError(Exception):
    """Something went wrong that no timing can be read through."""


# --------------------------------------------------------------------------- #
# A minimal WebSocket client (RFC 6455), text frames only.
#
# The standard library has no WebSocket client, and the point of this script is
# to need nothing installed. Only what one SignalR connection uses is here: a
# client handshake, masked text frames out, unmasked frames in, and ping/pong.
# --------------------------------------------------------------------------- #


class WebSocket:
    def __init__(self, sock: socket.socket) -> None:
        self._sock = sock
        self._buffer = b""

    @classmethod
    def connect(
        cls,
        url: str,
        *,
        headers: dict[str, str],
        timeout: float,
        ssl_context: ssl.SSLContext | None,
    ) -> WebSocket:
        parts = urlsplit(url)
        secure = parts.scheme == "wss"
        port = parts.port or (443 if secure else 80)
        host = parts.hostname or ""

        sock = socket.create_connection((host, port), timeout=timeout)

        if secure:
            context = ssl_context or ssl.create_default_context()
            sock = context.wrap_socket(sock, server_hostname=host)

        target = parts.path or "/"

        if parts.query:
            target += "?" + parts.query

        key = base64.b64encode(os.urandom(16)).decode()
        lines = [
            f"GET {target} HTTP/1.1",
            f"Host: {parts.netloc}",
            "Upgrade: websocket",
            "Connection: Upgrade",
            f"Sec-WebSocket-Key: {key}",
            "Sec-WebSocket-Version: 13",
        ]
        lines += [f"{name}: {value}" for name, value in headers.items()]

        sock.sendall(("\r\n".join(lines) + "\r\n\r\n").encode())

        websocket = cls(sock)
        status = websocket._read_handshake()

        if status != 101:
            websocket.close()
            raise BenchmarkError(
                f"the WebSocket upgrade was refused with HTTP {status}. "
                "A proxy that does not pass Upgrade through, or a /hubs route "
                "that never reaches the backend, looks exactly like this."
            )

        return websocket

    def _read_handshake(self) -> int:
        while b"\r\n\r\n" not in self._buffer:
            chunk = self._sock.recv(4096)

            if not chunk:
                raise BenchmarkError("the connection closed during the WebSocket handshake.")

            self._buffer += chunk

        head, _, rest = self._buffer.partition(b"\r\n\r\n")
        self._buffer = rest
        first = head.split(b"\r\n", 1)[0].decode("latin-1")

        try:
            return int(first.split(" ")[1])
        except (IndexError, ValueError) as error:
            raise BenchmarkError(f"unreadable HTTP status line: {first!r}") from error

    def _recv_exact(self, count: int) -> bytes:
        while len(self._buffer) < count:
            chunk = self._sock.recv(max(4096, count - len(self._buffer)))

            if not chunk:
                raise BenchmarkError("the connection closed mid-frame.")

            self._buffer += chunk

        taken, self._buffer = self._buffer[:count], self._buffer[count:]

        return taken

    def send_text(self, text: str) -> None:
        payload = text.encode()
        header = bytearray([0x81])  # FIN + opcode 1 (text).
        length = len(payload)

        # A client MUST mask every frame it sends (RFC 6455 section 5.3).
        if length < 126:
            header.append(0x80 | length)
        elif length < 1 << 16:
            header.append(0x80 | 126)
            header += length.to_bytes(2, "big")
        else:
            header.append(0x80 | 127)
            header += length.to_bytes(8, "big")

        mask = os.urandom(4)
        masked = bytes(byte ^ mask[index % 4] for index, byte in enumerate(payload))

        self._sock.sendall(bytes(header) + mask + masked)

    def recv_text(self) -> str | None:
        """The next text message, or None once the peer has closed."""
        message = bytearray()

        while True:
            first, second = self._recv_exact(2)
            final = bool(first & 0x80)
            opcode = first & 0x0F
            length = second & 0x7F

            if length == 126:
                length = int.from_bytes(self._recv_exact(2), "big")
            elif length == 127:
                length = int.from_bytes(self._recv_exact(8), "big")

            # A server frame is never masked; if one were, this would be wrong,
            # and SignalR's server does not send masked frames.
            payload = self._recv_exact(length) if length else b""

            if opcode == 0x8:  # Close.
                return None

            if opcode == 0x9:  # Ping -> pong with the same payload.
                self._send_control(0xA, payload)
                continue

            if opcode == 0xA:  # Pong.
                continue

            if opcode in (0x0, 0x1, 0x2):
                message += payload

                if final:
                    return message.decode("utf-8", "replace")

                continue

            raise BenchmarkError(f"unexpected WebSocket opcode 0x{opcode:x}.")

    def _send_control(self, opcode: int, payload: bytes) -> None:
        mask = os.urandom(4)
        masked = bytes(byte ^ mask[index % 4] for index, byte in enumerate(payload))

        self._sock.sendall(bytes([0x80 | opcode, 0x80 | len(payload)]) + mask + masked)

    def close(self) -> None:
        try:
            self._send_control(0x8, b"")
        except OSError:
            pass

        try:
            self._sock.close()
        except OSError:
            pass


# --------------------------------------------------------------------------- #
# The hub connection
# --------------------------------------------------------------------------- #


class HubConnection:
    """One SignalR connection to /hubs/chat, over a real WebSocket."""

    def __init__(self, socket_: WebSocket) -> None:
        self._socket = socket_
        self._pending = ""
        self._next_invocation = 0

    @classmethod
    def open(
        cls,
        base_url: str,
        token: str,
        *,
        timeout: float,
        ssl_context: ssl.SSLContext | None,
    ) -> HubConnection:
        negotiated = post_json(
            f"{base_url}/hubs/chat/negotiate?negotiateVersion=1",
            body=None,
            token=token,
            timeout=timeout,
            ssl_context=ssl_context,
        )

        transports = [
            entry.get("transport") for entry in negotiated.get("availableTransports", [])
        ]

        if "WebSockets" not in transports:
            raise BenchmarkError(
                "the hub did not offer the WebSockets transport "
                f"(it offered {transports or 'nothing'}). Behind a proxy this "
                "usually means WebSocket upgrades are not getting through."
            )

        connection_token = negotiated.get("connectionToken")

        if not connection_token:
            raise BenchmarkError("the negotiate response carried no connectionToken.")

        scheme = "wss" if base_url.startswith("https://") else "ws"
        authority = base_url.split("://", 1)[1]
        socket_ = WebSocket.connect(
            f"{scheme}://{authority}/hubs/chat?id={connection_token}",
            headers={"Authorization": f"Bearer {token}"},
            timeout=timeout,
            ssl_context=ssl_context,
        )

        connection = cls(socket_)
        connection._handshake()

        return connection

    def _handshake(self) -> None:
        self._send({"protocol": "json", "version": 1})
        reply = self._receive()

        if reply is None:
            raise BenchmarkError("the hub closed the connection before the handshake finished.")

        if reply.get("error"):
            raise BenchmarkError(f"the hub refused the handshake: {reply['error']}")

    def _send(self, message: dict[str, object]) -> None:
        self._socket.send_text(json.dumps(message, ensure_ascii=False) + RECORD_SEPARATOR)

    def _receive(self) -> dict[str, object] | None:
        """The next protocol message, or None once the hub has closed."""
        while RECORD_SEPARATOR not in self._pending:
            chunk = self._socket.recv_text()

            if chunk is None:
                return None

            self._pending += chunk

        record, _, self._pending = self._pending.partition(RECORD_SEPARATOR)

        return json.loads(record) if record.strip() else {}

    def send_message(self, text: str) -> TurnResult:
        """Streams one chat turn and times it, exactly as the app's chat screen
        does: a stream invocation of SendMessage, then stream items until the
        hub completes the stream."""
        self._next_invocation += 1
        invocation_id = str(self._next_invocation)

        result = TurnResult(prompt=text)
        started = time.monotonic()

        self._send(
            {
                "type": STREAM_INVOCATION,
                "invocationId": invocation_id,
                "target": "SendMessage",
                "arguments": [text],
            }
        )

        while True:
            message = self._receive()

            if message is None:
                result.failure = "the hub closed the connection mid-turn"
                break

            kind = message.get("type")

            if kind == PING:
                # Answering keeps the server's own keep-alive happy on a turn
                # that takes a minute.
                self._send({"type": PING})
                continue

            if kind == CLOSE:
                result.failure = f"the hub closed the connection ({message.get('error')})"
                break

            if kind == COMPLETION and message.get("invocationId") == invocation_id:
                if message.get("error"):
                    result.failure = str(message["error"])

                result.total_seconds = time.monotonic() - started
                break

            if kind != STREAM_ITEM or message.get("invocationId") != invocation_id:
                continue

            item = message.get("item") or {}
            now = time.monotonic()

            if item.get("isError"):
                result.errored = True
                result.total_seconds = now - started
                continue

            delta = item.get("textDelta")

            if delta:
                if result.first_token_seconds is None:
                    result.first_token_seconds = now - started

                result.deltas.append(delta)
                result.delta_times.append(now)
                result.reply += delta

            if item.get("isFinal"):
                result.crisis_flag = bool(item.get("crisisFlag"))

        if result.total_seconds is None:
            result.total_seconds = time.monotonic() - started

        return result

    def close(self) -> None:
        self._socket.close()


# --------------------------------------------------------------------------- #
# Results
# --------------------------------------------------------------------------- #


@dataclass
class TurnResult:
    prompt: str
    reply: str = ""
    first_token_seconds: float | None = None
    total_seconds: float | None = None
    deltas: list[str] = field(default_factory=list)
    delta_times: list[float] = field(default_factory=list)
    crisis_flag: bool = False
    errored: bool = False
    failure: str | None = None

    @property
    def looks_like_the_reply_bank(self) -> bool:
        """The reply bank streams its canned text three words at a time, 40 ms
        apart (Services/Chat/DialogueEngineService.cs). A model streams tokens,
        which are usually a word or less. So a reply whose pieces are nearly all
        exactly three words came from the bank.

        A heuristic, because the hub does not tell a client which answered. The
        authoritative count comes from the backend's own log line, which
        --compose-logs reads; the two should agree.
        """
        if len(self.deltas) < 3:
            return False

        three_word = sum(1 for delta in self.deltas if len(delta.split()) == 3)

        return three_word / len(self.deltas) >= 0.6

    @property
    def verdict(self) -> str:
        if self.failure:
            return "failed"

        if self.errored:
            return "error chunk"

        if not self.reply.strip():
            return "empty"

        return "reply bank" if self.looks_like_the_reply_bank else "model"


def percentile(values: list[float], fraction: float) -> float:
    ordered = sorted(values)
    index = min(len(ordered) - 1, max(0, round(fraction * (len(ordered) - 1))))

    return ordered[index]


# --------------------------------------------------------------------------- #
# HTTP helpers
# --------------------------------------------------------------------------- #


def post_json(
    url: str,
    *,
    body: dict[str, object] | None,
    token: str | None,
    timeout: float,
    ssl_context: ssl.SSLContext | None,
) -> dict[str, object]:
    data = json.dumps(body).encode() if body is not None else b""
    request = urllib.request.Request(url, data=data, method="POST")
    request.add_header("Content-Type", "application/json")
    request.add_header("Content-Length", str(len(data)))

    if token:
        request.add_header("Authorization", f"Bearer {token}")

    try:
        with urllib.request.urlopen(request, timeout=timeout, context=ssl_context) as response:
            payload = response.read()
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", "replace")[:200]
        raise BenchmarkError(f"POST {url} answered {error.code}: {detail}") from error
    except urllib.error.URLError as error:
        raise BenchmarkError(f"POST {url} did not answer: {error.reason}") from error

    return json.loads(payload) if payload else {}


def get_status(
    url: str, *, timeout: float, ssl_context: ssl.SSLContext | None
) -> tuple[int, str]:
    try:
        with urllib.request.urlopen(url, timeout=timeout, context=ssl_context) as response:
            return response.status, response.read().decode("utf-8", "replace")[:200]
    except urllib.error.HTTPError as error:
        return error.code, error.read().decode("utf-8", "replace")[:200]
    except urllib.error.URLError as error:
        raise BenchmarkError(f"GET {url} did not answer: {error.reason}") from error


# --------------------------------------------------------------------------- #
# The backend's own account of the fallbacks
# --------------------------------------------------------------------------- #


def read_fallback_logs(
    compose_files: list[str], project: str | None, since_seconds: float
) -> tuple[list[str], list[str]] | None:
    """The reasons the backend logged while the benchmark ran, or None when the
    logs could not be read (not on the server, no permission to the daemon)."""
    command = ["docker", "compose"]

    for path in compose_files:
        command += ["-f", path]

    if project:
        command += ["-p", project]

    command += [
        "logs",
        "--no-color",
        "--no-log-prefix",
        f"--since={int(since_seconds) + 2}s",
        "backend",
    ]

    try:
        finished = subprocess.run(
            command,
            cwd=REPO_ROOT,
            capture_output=True,
            text=True,
            timeout=60,
            check=False,
        )
    except (OSError, subprocess.SubprocessError):
        return None

    if finished.returncode != 0:
        return None

    output = finished.stdout + finished.stderr

    return FALLBACK_LOG.findall(output), INTERRUPTED_LOG.findall(output)


# --------------------------------------------------------------------------- #
# Entry point
# --------------------------------------------------------------------------- #


def domain_from_env_file() -> str | None:
    env_file = REPO_ROOT / ".env"

    if not env_file.is_file():
        return None

    for line in env_file.read_text(encoding="utf-8", errors="replace").splitlines():
        name, separator, value = line.partition("=")

        if separator and name.strip() == "WARDLINE_DOMAIN":
            return value.strip().strip('"').strip("'") or None

    return None


def resolve_base_url(given: str | None) -> str:
    if given:
        return given.rstrip("/")

    domain = os.environ.get("WARDLINE_DOMAIN") or domain_from_env_file()

    if not domain:
        raise BenchmarkError(
            "no address to test. Pass --base-url https://your-domain, or run this "
            "from a checkout whose .env sets WARDLINE_DOMAIN."
        )

    return f"https://{domain}"


def parse_arguments() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Times ten Bulgarian chat turns through the deployed chat hub.",
    )
    parser.add_argument(
        "--base-url",
        help="Public address, e.g. https://wardlineai.duckdns.org. "
        "Defaults to https://$WARDLINE_DOMAIN, or to WARDLINE_DOMAIN from ./.env.",
    )
    parser.add_argument(
        "--insecure",
        action="store_true",
        help="Do not verify the TLS certificate. For a local stack whose Caddy "
        "uses `tls internal`; never needed against the real domain.",
    )
    parser.add_argument(
        "--turns",
        type=int,
        default=len(TURNS),
        metavar="N",
        help=f"How many of the {len(TURNS)} turns to send (default: all of them).",
    )
    parser.add_argument(
        "--timeout",
        type=float,
        default=240.0,
        metavar="SECONDS",
        help="Socket timeout for one turn (default: 240). Keep it comfortably "
        "above Chat__FirstTokenTimeoutSeconds.",
    )
    parser.add_argument(
        "--compose-logs",
        dest="compose_logs",
        action="store_true",
        default=True,
        help="Read the backend's log afterwards for its own count of reply-bank "
        "fallbacks (the default; needs the Docker daemon, so it works on the server).",
    )
    parser.add_argument(
        "--no-compose-logs",
        dest="compose_logs",
        action="store_false",
        help="Skip the log check and rely on the per-turn heuristic alone.",
    )
    parser.add_argument(
        "--compose-file",
        action="append",
        default=[],
        metavar="PATH",
        help="A compose file for the log check. Repeatable. Omit it on the "
        "server, where .env sets COMPOSE_FILE.",
    )
    parser.add_argument(
        "--project",
        help="Compose project name for the log check, if not the one .env sets.",
    )
    parser.add_argument(
        "--show-replies",
        action="store_true",
        help="Print each reply in full. Off by default: the replies are a "
        "person's chat, even a synthetic one, and a benchmark does not need them "
        "in a terminal or a log.",
    )

    return parser.parse_args()


def main() -> int:
    arguments = parse_arguments()

    try:
        base_url = resolve_base_url(arguments.base_url)
    except BenchmarkError as error:
        print(f"error: {error}", file=sys.stderr)
        return 2

    ssl_context: ssl.SSLContext | None = None

    if arguments.insecure and base_url.startswith("https://"):
        ssl_context = ssl.create_default_context()
        ssl_context.check_hostname = False
        ssl_context.verify_mode = ssl.CERT_NONE

    prompts = TURNS[: max(1, arguments.turns)]

    print(f"Address      {base_url}")
    print(f"Turns        {len(prompts)}")
    print(f"Certificate  {'not verified (--insecure)' if ssl_context else 'verified'}")
    print()

    started_at = time.monotonic()
    connection: HubConnection | None = None

    try:
        status, body = get_status(
            f"{base_url}/health", timeout=arguments.timeout, ssl_context=ssl_context
        )

        if status != 200:
            print(f"error: GET /health answered {status}: {body}", file=sys.stderr)
            return 2

        print("GET /health             200 through the proxy")

        session = post_json(
            f"{base_url}/session",
            body=None,
            token=None,
            timeout=arguments.timeout,
            ssl_context=ssl_context,
        )
        token = str(session.get("sessionToken") or "")

        if not token:
            print(
                "error: POST /session answered without a sessionToken: "
                f"{sorted(session)}",
                file=sys.stderr,
            )
            return 2

        print("POST /session           201, session token issued")

        connection = HubConnection.open(
            base_url,
            token,
            timeout=arguments.timeout,
            ssl_context=ssl_context,
        )
        print("WebSocket /hubs/chat    connected, SignalR handshake accepted")
        print()

        results: list[TurnResult] = []

        for index, prompt in enumerate(prompts, start=1):
            result = connection.send_message(prompt)
            results.append(result)

            first = (
                f"{result.first_token_seconds:6.2f}s"
                if result.first_token_seconds is not None
                else "     --"
            )
            total = f"{result.total_seconds:6.2f}s" if result.total_seconds else "     --"

            print(
                f"turn {index:2}  first token {first}   total {total}   "
                f"{len(result.reply):4} chars   {result.verdict}"
            )

            if result.failure:
                print(f"         {result.failure}")

            if arguments.show_replies and result.reply:
                print(f"         {result.reply}")

    except BenchmarkError as error:
        print(f"\nerror: {error}", file=sys.stderr)
        return 2
    except KeyboardInterrupt:
        print("\ninterrupted", file=sys.stderr)
        return 130
    except (OSError, ssl.SSLError) as error:
        print(f"\nerror: the connection failed: {error}", file=sys.stderr)
        return 2
    finally:
        if connection is not None:
            connection.close()

    return report(results, arguments, time.monotonic() - started_at)


def report(results: list[TurnResult], arguments: argparse.Namespace, elapsed: float) -> int:
    model_turns = [result for result in results if result.verdict == "model"]
    bank_turns = [result for result in results if result.verdict == "reply bank"]
    broken = [result for result in results if result.verdict in ("failed", "error chunk", "empty")]

    print()
    print("Summary")
    print("-------")

    first_tokens = [
        result.first_token_seconds
        for result in model_turns
        if result.first_token_seconds is not None
    ]
    totals = [result.total_seconds for result in model_turns if result.total_seconds is not None]

    if first_tokens:
        print(
            f"first token   median {statistics.median(first_tokens):6.2f}s"
            f"   p90 {percentile(first_tokens, 0.9):6.2f}s"
            f"   max {max(first_tokens):6.2f}s"
        )
        print(
            f"whole reply   median {statistics.median(totals):6.2f}s"
            f"   p90 {percentile(totals, 0.9):6.2f}s"
            f"   max {max(totals):6.2f}s"
        )

        if len(first_tokens) > 1:
            # Turn 1 pays for a prompt the model has never seen. Everything
            # after it reuses the cached prefix, which is the steady state the
            # jury will actually meet.
            print(
                f"              excluding turn 1: first-token median "
                f"{statistics.median(first_tokens[1:]):.2f}s, "
                f"max {max(first_tokens[1:]):.2f}s"
            )
    else:
        print("first token   no turn was answered by the model")

    print(f"answered by   model {len(model_turns)}, reply bank {len(bank_turns)}", end="")
    print(f", broken {len(broken)}" if broken else "")
    print(f"wall clock    {elapsed:.1f}s for {len(results)} turns")

    logged_reasons: list[str] = []

    if arguments.compose_logs:
        logged = read_fallback_logs(arguments.compose_file, arguments.project, elapsed)

        if logged is None:
            print(
                "backend log   could not be read (no Docker daemon here?); the "
                "per-turn verdicts above are the heuristic only"
            )
        else:
            fallbacks, interruptions = logged
            logged_reasons = fallbacks
            print(f"backend log   {len(fallbacks)} reply-bank fallback(s)", end="")
            print(f", {len(interruptions)} interrupted repl(y/ies)" if interruptions else "")

            for reason in sorted(set(fallbacks)):
                print(f"              fallback reason: {reason} "
                      f"(x{fallbacks.count(reason)})")

            for reason in sorted(set(interruptions)):
                print(f"              broke off: {reason} (x{interruptions.count(reason)})")

    print()

    if broken:
        print("VERDICT  turns failed outright. Read `docker compose logs backend`")
        print("         and `docker compose logs ai-service` before touching the profile.")
        return 1

    if bank_turns:
        print(f"VERDICT  {len(bank_turns)} of {len(results)} turns fell back to the reply bank.")

        # "no first token in time" is the slow-CPU case and the only one the
        # profile can do anything about. Everything else -- a 503, an
        # unreachable Ollama -- means the model is not actually answering, and
        # tuning the profile would be tuning the wrong thing.
        not_about_speed = sorted(
            {reason for reason in logged_reasons if "first token" not in reason}
        )

        if not_about_speed:
            print(f"         The backend's reason was: {', '.join(not_about_speed)}.")
            print("         That is not a CPU problem -- the model never answered at all.")
            print("         Check that it is pulled and that Ollama is up:")
            print("           docker compose exec ollama ollama list")
            print("           docker compose logs ai-service | tail -40")
            print("         Fix that first, then measure the profile.")
            return 1

        print("         The CPU is not keeping up with the current profile. In")
        print("         .env.production.example order: lower CHAT_HISTORY_WINDOW,")
        print("         lower LLM_NUM_PREDICT, try a different LLM_NUM_THREAD, and")
        print("         only then raise CHAT_FIRST_TOKEN_TIMEOUT_SECONDS -- a")
        print("         deadline the user waits out is not a fix on its own.")
        return 1

    deadline = os.environ.get("CHAT_FIRST_TOKEN_TIMEOUT_SECONDS")
    headroom = ""

    if deadline and first_tokens:
        try:
            headroom = (
                f" The slowest first token used "
                f"{max(first_tokens) / float(deadline) * 100:.0f}% of the deadline."
            )
        except (TypeError, ValueError, ZeroDivisionError):
            headroom = ""

    print(f"VERDICT  every turn was answered by the model.{headroom}")
    print("         Keep the profile. Re-run this after any change to it.")

    return 0


if __name__ == "__main__":
    sys.exit(main())
