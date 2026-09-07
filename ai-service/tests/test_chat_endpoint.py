"""POST /chat — the contract the C# backend calls.

The flow's own graph logic is tested in test_chat_flow.py. What matters here
is the wire shape: the request the backend actually sends (snake_case, the
one deliberate exception — see ChatTurnRequest in app/main.py), and a
response it can persist and round-trip, for whichever persona it names.
"""

from fastapi.testclient import TestClient

from app.chat_flow import flow_nodes, start_node_id
from app.main import app

client = TestClient(app)


def test_a_first_turn_needs_only_a_persona():
    response = client.post("/chat", json={"persona": "psychologist"})

    assert response.status_code == 200

    body = response.json()

    assert set(body) == {"reply_text", "options", "next_node_id", "emotion_tag", "crisis_flag"}
    assert body["next_node_id"] == start_node_id("psychologist")
    assert body["crisis_flag"] is False
    assert isinstance(body["options"], list)

    for option in body["options"]:
        assert set(option) == {"id", "label"}


def test_an_option_id_advances_the_conversation():
    first = client.post("/chat", json={"persona": "psychologist"}).json()
    chosen = first["options"][0]

    second = client.post(
        "/chat",
        json={
            "persona": "psychologist",
            "current_node_id": first["next_node_id"],
            "option_id": chosen["id"],
        },
    ).json()

    assert (
        second["next_node_id"] != first["next_node_id"]
        or second["reply_text"] != first["reply_text"]
    )


def test_an_unknown_current_node_id_resets_to_the_start_rather_than_erroring():
    response = client.post(
        "/chat",
        json={"persona": "psychologist", "current_node_id": "not-a-real-node"},
    )

    assert response.status_code == 200
    assert response.json()["next_node_id"] == start_node_id("psychologist")


def test_a_crisis_phrase_in_free_text_yields_the_crisis_flag_and_an_sos_pointer():
    response = client.post(
        "/chat",
        json={
            "persona": "psychologist",
            "current_node_id": start_node_id("psychologist"),
            "free_text": "Искам да се самоубия",
        },
    )
    body = response.json()

    assert response.status_code == 200
    assert body["crisis_flag"] is True
    assert "112" in body["reply_text"]
    # A crisis reply must offer a way to continue, not end the conversation.
    assert body["options"]


def test_forwarded_fields_this_endpoint_does_not_read_are_accepted():
    response = client.post(
        "/chat",
        json={"persona": "psychologist", "somethingAddedLater": {"nested": True}},
    )

    assert response.status_code == 200


def test_an_unsupported_persona_is_refused():
    response = client.post("/chat", json={"persona": "friend"})

    assert response.status_code == 422


def test_a_missing_persona_is_refused():
    assert client.post("/chat", json={}).status_code == 422


def test_chat_holds_no_database_credentials():
    """Stateless like every other endpoint: no DB, and nothing here proves
    otherwise by crashing when asked to answer twice."""
    client.post("/chat", json={"persona": "psychologist"})
    client.post("/chat", json={"persona": "psychologist"})

    assert app.state.settings.database_url is None


# ---------------------------------------------------------------------------
# TASK-020: the parent persona uses its own, separate flow
# ---------------------------------------------------------------------------


def test_a_parent_persona_opens_at_the_parent_flows_own_start_node():
    response = client.post("/chat", json={"persona": "parent"})
    body = response.json()

    assert response.status_code == 200
    assert body["next_node_id"] == start_node_id("parent")
    assert body["reply_text"] == flow_nodes("parent")[start_node_id("parent")].bot_message


def test_a_psychologist_conversation_never_lands_on_a_parent_only_node():
    """The regression this whole feature must not cause: TASK-018's own
    conversation stays exactly what it was."""
    parent_only_ids = set(flow_nodes("parent")) - set(flow_nodes("psychologist"))

    node_id = start_node_id("psychologist")

    for _ in range(20):
        turn = client.post(
            "/chat", json={"persona": "psychologist", "current_node_id": node_id}
        ).json()

        assert turn["next_node_id"] not in parent_only_ids

        if not turn["options"]:
            break

        chosen_option_id = turn["options"][0]["id"]
        turn = client.post(
            "/chat",
            json={
                "persona": "psychologist",
                "current_node_id": turn["next_node_id"],
                "option_id": chosen_option_id,
            },
        ).json()
        node_id = turn["next_node_id"]


def test_the_parent_crisis_reply_also_points_to_sos_but_reads_differently():
    parent_response = client.post(
        "/chat",
        json={
            "persona": "parent",
            "current_node_id": start_node_id("parent"),
            "free_text": "Искам да се самоубия",
        },
    ).json()
    psychologist_response = client.post(
        "/chat",
        json={
            "persona": "psychologist",
            "current_node_id": start_node_id("psychologist"),
            "free_text": "Искам да се самоубия",
        },
    ).json()

    assert parent_response["crisis_flag"] is True
    assert "112" in parent_response["reply_text"]
    assert parent_response["reply_text"] != psychologist_response["reply_text"]
