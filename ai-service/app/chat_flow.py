"""The companion chat's guided conversations — TASK-018 (psychologist) and
TASK-020 (parent), rebuilt with no external LLM: WardlineAI calls no
external model anywhere, so every turn of either conversation is a lookup
into a hand-written flow rather than anything generated.

Each persona's flow is DATA, not code: app/data/psychologist_flow.json and
app/data/parent_flow.json each hold every node their own conversation can be
in, in Bulgarian, and changing what a persona says or which paths it offers
is a data edit, not a release of this service or the client. This module
only walks whichever graph the caller's persona names.

DOES NOT IMPLEMENT: the full emotion taxonomy (TASK-019) — emotion_tag is a
placeholder here — or prediction (TASK-021).
"""

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Final

_DATA_DIR = Path(__file__).resolve().parent / "data"

# One flow file per persona. Adding a persona is adding a row here and its
# own data file — nothing else in this module names a persona directly.
_FLOW_PATHS: Final[dict[str, Path]] = {
    "psychologist": _DATA_DIR / "psychologist_flow.json",
    "parent": _DATA_DIR / "parent_flow.json",
}

# A small, documented list of Bulgarian phrases that signal acute self-harm
# or overdose risk. This is deliberately not a full taxonomy — TASK-019 is
# where a real one belongs — and deliberately biased toward false positives:
# showing the crisis node to someone who did not need it costs one extra
# reply; missing someone who did is the failure this list exists to avoid.
# Matched as a case-insensitive substring of whatever free text arrives, and
# shared by every persona: a parent describing what their child said is
# exactly as worth catching as the person in recovery saying it themselves.
CRISIS_KEYWORDS: Final[tuple[str, ...]] = (
    "самоубийство",
    "самоубия",
    "да се убия",
    "искам да умра",
    "не искам да живея",
    "не искам да съм жив",
    "да си отида завинаги",
    "да сложа край на всичко",
    "да свърша с живота си",
    # Stem, not a specific conjugation — matches "предозирах", "предозиране",
    # "предозирам" and any other form built on the same root.
    "предозир",
    "да се нараня",
    "да си навредя",
    "порязвам се",
    "режа се",
)


class ChatFlowError(ValueError):
    """A request this engine cannot honour — an unsupported persona, at present."""


@dataclass(frozen=True)
class FlowOption:
    id: str
    label: str
    next: str


@dataclass(frozen=True)
class FlowNode:
    id: str
    bot_message: str
    options: tuple[FlowOption, ...]
    tags: tuple[str, ...]


@dataclass(frozen=True)
class _Flow:
    """One persona's whole graph. Node ids are only unique within a single
    flow — two personas may each have their own "closing" node — so a turn
    always resolves ids against the one flow its own persona names, never
    against another persona's."""

    nodes: dict[str, FlowNode]
    start_node_id: str
    crisis_node_id: str


@dataclass(frozen=True)
class ChatTurn:
    """What one call into the flow hands back — always resolved, never a
    guess: reply_text and options always describe a real node, and
    next_node_id is exactly what the caller should send back as
    current_node_id on the following turn."""

    reply_text: str
    options: tuple[FlowOption, ...]
    next_node_id: str
    emotion_tag: str
    crisis_flag: bool

    def as_dict(self) -> dict[str, object]:
        # snake_case, unlike every other endpoint's response here — see
        # ChatTurnRequest in app/main.py for why this one contract is the
        # exception.
        return {
            "reply_text": self.reply_text,
            "options": [{"id": option.id, "label": option.label} for option in self.options],
            "next_node_id": self.next_node_id,
            "emotion_tag": self.emotion_tag,
            "crisis_flag": self.crisis_flag,
        }


def _load_flow(path: Path) -> _Flow:
    raw = json.loads(path.read_text(encoding="utf-8"))

    start_node_id = raw["start_node_id"]
    crisis_node_id = raw["crisis_node_id"]

    nodes = {
        node_id: FlowNode(
            id=node_id,
            bot_message=node["bot_message"],
            tags=tuple(node.get("tags", [])),
            options=tuple(
                FlowOption(id=option["id"], label=option["label"], next=option["next"])
                for option in node.get("options", [])
            ),
        )
        for node_id, node in raw["nodes"].items()
    }

    if start_node_id not in nodes:
        raise ChatFlowError(f"start_node_id '{start_node_id}' names no node in '{path.name}'.")

    if crisis_node_id not in nodes:
        raise ChatFlowError(f"crisis_node_id '{crisis_node_id}' names no node in '{path.name}'.")

    for node in nodes.values():
        for option in node.options:
            if option.next not in nodes:
                raise ChatFlowError(
                    f"Node '{node.id}' option '{option.id}' points to unknown node "
                    f"'{option.next}' in '{path.name}'."
                )

    return _Flow(nodes=nodes, start_node_id=start_node_id, crisis_node_id=crisis_node_id)


_FLOWS: Final[dict[str, _Flow]] = {
    persona: _load_flow(path) for persona, path in _FLOW_PATHS.items()
}

SUPPORTED_PERSONAS: Final[tuple[str, ...]] = tuple(_FLOWS)

EMOTION_PLACEHOLDER: Final[str] = "neutral"


def start_node_id(persona: str) -> str:
    """The node a brand-new conversation in this persona opens at."""
    return _FLOWS[persona].start_node_id


def crisis_node_id(persona: str) -> str:
    """The node this persona resolves to on a crisis match."""
    return _FLOWS[persona].crisis_node_id


def flow_nodes(persona: str) -> dict[str, FlowNode]:
    """Every node in this persona's own graph, keyed by id."""
    return _FLOWS[persona].nodes


def _is_crisis(free_text: str | None) -> bool:
    if not free_text:
        return False

    lowered = free_text.lower()

    return any(keyword in lowered for keyword in CRISIS_KEYWORDS)


def _resolve_current_node(flow: _Flow, current_node_id: str | None) -> FlowNode:
    """An absent or unknown node id resets safely to the start of this
    flow rather than raising — a stale id from before a flow-data edit, a
    brand-new conversation with nothing to resume, or a persona switch
    whose previous id belongs to a different persona's graph entirely, must
    never break a conversation."""
    if current_node_id is not None and current_node_id in flow.nodes:
        return flow.nodes[current_node_id]

    return flow.nodes[flow.start_node_id]


def advance(
    persona: str,
    current_node_id: str | None,
    option_id: str | None,
    free_text: str | None,
) -> ChatTurn:
    """One turn of the guided conversation, in whichever persona's flow the
    caller names.

    Crisis detection runs first and, on a match, overrides whatever node the
    conversation was actually in — the calm, worded pointer to help always
    wins over wherever the flow happened to be, and the caller's next turn
    resumes from that persona's own crisis node.

    With no option_id, this renders the current node without moving past
    it — the "what does this conversation look like right now" read a fresh
    connection needs, and also how a brand-new conversation
    (current_node_id is None) reaches the start node on its very first turn.

    An option_id that does not belong to the current node — a stale client,
    or a flow-data edit that removed it — resets to the start node rather
    than raising, the same safety an unknown current_node_id gets.
    """
    if persona not in SUPPORTED_PERSONAS:
        raise ChatFlowError(f"'{persona}' is not a persona this service can speak as.")

    flow = _FLOWS[persona]

    if _is_crisis(free_text):
        crisis_node = flow.nodes[flow.crisis_node_id]

        return ChatTurn(
            reply_text=crisis_node.bot_message,
            options=crisis_node.options,
            next_node_id=crisis_node.id,
            emotion_tag=EMOTION_PLACEHOLDER,
            crisis_flag=True,
        )

    current = _resolve_current_node(flow, current_node_id)

    if option_id is None:
        target = current
    else:
        chosen = next((option for option in current.options if option.id == option_id), None)
        target = flow.nodes[chosen.next] if chosen is not None else flow.nodes[flow.start_node_id]

    return ChatTurn(
        reply_text=target.bot_message,
        options=target.options,
        next_node_id=target.id,
        emotion_tag=EMOTION_PLACEHOLDER,
        crisis_flag=False,
    )
