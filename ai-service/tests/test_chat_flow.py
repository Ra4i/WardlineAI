"""The guided companion chat's own logic, tested as a pure function.

The wire shape POST /chat exposes is tested in test_chat_endpoint.py; what
matters here is the graph walk itself — which option leads where, what
resets to the start, that a crisis phrase always wins, and that each
persona's own flow is what it walks, never the other's.
"""

import pytest

from app.chat_flow import (
    SUPPORTED_PERSONAS,
    ChatFlowError,
    advance,
    crisis_node_id,
    flow_nodes,
    start_node_id,
)

# ---------------------------------------------------------------------------
# Opening and re-rendering
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_a_fresh_conversation_opens_at_the_start_node(persona):
    turn = advance(persona, current_node_id=None, option_id=None, free_text=None)

    assert turn.next_node_id == start_node_id(persona)
    assert turn.reply_text
    assert turn.options
    assert turn.crisis_flag is False


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_rendering_the_current_node_again_does_not_advance(persona):
    """No option_id is a peek, not a move: current_node_id round-trips."""
    first = advance(persona, current_node_id=None, option_id=None, free_text=None)
    second = advance(persona, current_node_id=first.next_node_id, option_id=None, free_text=None)

    assert second.next_node_id == first.next_node_id
    assert second.reply_text == first.reply_text
    assert second.options == first.options


# ---------------------------------------------------------------------------
# Advancing through the graph
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_picking_an_option_advances_to_the_node_it_names(persona):
    start = advance(persona, current_node_id=None, option_id=None, free_text=None)
    chosen = start.options[0]

    turn = advance(persona, current_node_id=start.next_node_id, option_id=chosen.id, free_text=None)

    assert turn.next_node_id == chosen.next
    assert turn.reply_text == flow_nodes(persona)[chosen.next].bot_message


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_a_full_conversation_can_be_walked_option_by_option(persona):
    """The path a person actually takes: pick the first option every time,
    and never land anywhere unknown."""
    nodes = flow_nodes(persona)
    node_id = start_node_id(persona)
    seen = set()

    for _ in range(20):
        turn = advance(persona, current_node_id=node_id, option_id=None, free_text=None)

        assert turn.next_node_id in nodes

        if not turn.options:
            break

        node_id = turn.options[0].next
        seen.add(node_id)

    # A conversation that only ever picks the first option should still
    # reach more than just the start node — the graph is not a dead end.
    assert len(seen) > 1


# ---------------------------------------------------------------------------
# Safe resets
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_an_unknown_current_node_id_resets_to_the_start(persona):
    turn = advance(persona, current_node_id="not-a-real-node", option_id=None, free_text=None)

    assert turn.next_node_id == start_node_id(persona)


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_an_option_id_that_does_not_belong_to_the_current_node_resets_to_the_start(persona):
    start = advance(persona, current_node_id=None, option_id=None, free_text=None)

    turn = advance(
        persona, current_node_id=start.next_node_id, option_id="not-offered-here", free_text=None
    )

    assert turn.next_node_id == start_node_id(persona)


def test_a_node_id_left_over_from_another_personas_flow_is_unknown_here():
    """Persona is resolved from the user's mode on every turn (see
    ChatHub) and can change between turns of the same stored conversation.
    A node id that belonged to the other persona's graph must be treated
    exactly like any other unknown id — reset, not misread."""
    psychologist_turn = advance(
        "psychologist", current_node_id=None, option_id=None, free_text=None
    )

    turn = advance(
        "parent", current_node_id=psychologist_turn.next_node_id, option_id=None, free_text=None
    )

    assert turn.next_node_id == start_node_id("parent")


# ---------------------------------------------------------------------------
# Crisis detection — one shared keyword list, one node per persona
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
@pytest.mark.parametrize(
    "phrase",
    [
        "Искам да се самоубия",
        "Не искам да живея повече",
        "мисля да предозирам",
        "Порязвам се напоследък",
    ],
)
def test_a_crisis_phrase_in_free_text_returns_the_crisis_node(persona, phrase):
    turn = advance(
        persona, current_node_id=start_node_id(persona), option_id=None, free_text=phrase
    )

    assert turn.crisis_flag is True
    assert turn.next_node_id == crisis_node_id(persona)
    assert turn.reply_text == flow_nodes(persona)[crisis_node_id(persona)].bot_message


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_a_crisis_phrase_overrides_whatever_option_was_also_sent(persona):
    start = advance(persona, current_node_id=None, option_id=None, free_text=None)

    turn = advance(
        persona,
        current_node_id=start.next_node_id,
        option_id=start.options[0].id,
        free_text="искам да си отида завинаги",
    )

    assert turn.crisis_flag is True
    assert turn.next_node_id == crisis_node_id(persona)


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_ordinary_free_text_is_not_mistaken_for_a_crisis(persona):
    turn = advance(
        persona, current_node_id=start_node_id(persona), option_id=None, free_text="Добре съм днес"
    )

    assert turn.crisis_flag is False
    assert turn.next_node_id == start_node_id(persona)


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_the_crisis_node_offers_a_way_to_continue(persona):
    """TASK-018's own requirement, true for every persona: a crisis reply
    offers to continue, it does not end the conversation outright."""
    crisis_node = flow_nodes(persona)[crisis_node_id(persona)]

    assert crisis_node.options


def test_the_parent_crisis_wording_is_distinct_from_the_psychologists():
    """TASK-020's own requirement: guidance distinct in tone/content from
    the psychologist flow — proved here on the one node both persona's
    crisis paths share a purpose with, not just on the ordinary ones."""
    parent_crisis = flow_nodes("parent")[crisis_node_id("parent")]
    psychologist_crisis = flow_nodes("psychologist")[crisis_node_id("psychologist")]

    assert parent_crisis.bot_message != psychologist_crisis.bot_message
    # Addressed to the parent about their child, not to the person at risk
    # about themselves.
    assert "детето" in parent_crisis.bot_message.lower()


# ---------------------------------------------------------------------------
# Persona validation
# ---------------------------------------------------------------------------


def test_an_unsupported_persona_is_refused():
    with pytest.raises(ChatFlowError):
        advance("friend", current_node_id=None, option_id=None, free_text=None)


def test_every_supported_persona_actually_has_a_flow():
    assert set(SUPPORTED_PERSONAS) == {"psychologist", "parent"}


# ---------------------------------------------------------------------------
# Flow data integrity
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_every_option_names_a_real_node(persona):
    nodes = flow_nodes(persona)

    for node in nodes.values():
        for option in node.options:
            assert option.next in nodes


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_every_option_id_is_unique_within_its_own_node(persona):
    for node in flow_nodes(persona).values():
        option_ids = [option.id for option in node.options]

        assert len(option_ids) == len(set(option_ids))


@pytest.mark.parametrize("persona", SUPPORTED_PERSONAS)
def test_a_path_exists_from_every_node_toward_professional_help(persona):
    """Every persona requires at least one path that always routes toward
    talking to a real person — proved here by checking it is reachable from
    every node in at most a handful of hops, not only from the one place it
    was written in by hand."""
    nodes = flow_nodes(persona)
    professional_help_ids = {node.id for node in nodes.values() if "professional_help" in node.tags}

    assert professional_help_ids

    for node_id in nodes:
        assert _reaches(nodes, node_id, professional_help_ids, max_hops=6)


def _reaches(nodes, start_id, targets, max_hops):
    frontier = {start_id}
    seen = set(frontier)

    for _ in range(max_hops):
        if frontier & targets:
            return True

        frontier = {
            option.next
            for node_id in frontier
            for option in nodes[node_id].options
            if option.next not in seen
        }

        seen |= frontier

        if not frontier:
            break

    return bool(frontier & targets)
