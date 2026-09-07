"""POST /predict-risk: the wire contract the C# backend depends on.

What a given bundle yields is tested in ``test_risk_prediction.py``, against
the pure function itself. What is tested here is the endpoint around it — the
field names and aliases the backend sends, that the three signal sources come
from the request rather than a database, and that a bundle too thin to
forecast from comes back as a result rather than an error — the same split
``test_analyze_diary.py`` keeps for ``analyze_diary``.
"""

from datetime import date, timedelta

from fastapi.testclient import TestClient

from app import risk_prediction_config as tuning
from app.main import app

client = TestClient(app)

# A Monday, so weekday arithmetic reads the way it is written.
START = date(2026, 3, 2)


def diary_entry(day: int, craving: int = 2, triggers: list[str] | None = None) -> dict:
    """One diary entry in exactly the shape the backend sends for prediction."""
    return {
        "entryDate": (START + timedelta(days=day)).isoformat(),
        "craving": craving,
        "triggers": triggers or [],
    }


def chat_signal(day: int, emotion_tag: str) -> dict:
    return {"entryDate": (START + timedelta(days=day)).isoformat(), "emotionTag": emotion_tag}


def task_signal(day: int, completed: bool) -> dict:
    return {"entryDate": (START + timedelta(days=day)).isoformat(), "completed": completed}


def predict(
    diary: list[dict], chat: list[dict] | None = None, tasks: list[dict] | None = None
) -> dict:
    response = client.post(
        "/predict-risk",
        json={"diary": diary, "chat": chat or [], "tasks": tasks or []},
    )

    assert response.status_code == 200

    return response.json()


def test_an_empty_bundle_comes_back_as_not_enough_data():
    body = predict(diary=[])

    assert body["status"] == tuning.STATUS_NOT_ENOUGH_DATA
    assert body["entryCount"] == 0
    assert body["minimumEntries"] == tuning.MINIMUM_DIARY_ENTRIES
    assert body["predictions"] == []


# A request naming none of the three keys at all is the same as an empty
# bundle — every field is optional, so a caller with no chat or task history
# yet does not have to send empty arrays for them explicitly.
def test_a_request_with_no_fields_at_all_is_accepted():
    response = client.post("/predict-risk", json={})

    assert response.status_code == 200
    assert response.json()["status"] == tuning.STATUS_NOT_ENOUGH_DATA


# The task's verification case, end to end through the endpoint: three weeks
# in which Fridays run high and carry a conflict trigger must produce both a
# weekday and a trigger-correlation prediction.
def test_a_known_cross_signal_pattern_yields_matching_predictions():
    entries = [
        diary_entry(day, craving=8, triggers=["конфликт"])
        if (START + timedelta(days=day)).weekday() == 4
        else diary_entry(day, craving=2)
        for day in range(21)
    ]

    body = predict(entries)

    assert body["status"] == tuning.STATUS_OK
    assert body["entryCount"] == 21

    kinds = {prediction["kind"] for prediction in body["predictions"]}
    assert tuning.KIND_WEEKDAY_SPIKE in kinds
    assert tuning.KIND_TRIGGER_CORRELATION in kinds


# Chat and task signals genuinely change the answer — the cross-signal half
# of this feature, exercised through the wire rather than the pure function.
def test_chat_and_task_signals_are_read_from_the_request():
    high_days = range(0, 21, 3)
    entries = [
        diary_entry(day, craving=8 if day in high_days else 2) for day in range(21)
    ]
    chat = [chat_signal(day, "тревожност") for day in high_days]

    body = predict(entries, chat=chat)

    kinds = {prediction["kind"] for prediction in body["predictions"]}
    assert tuning.KIND_EMOTION_CORRELATION in kinds


def test_every_prediction_has_the_shape_the_backend_stores():
    entries = [
        diary_entry(day, craving=8, triggers=["конфликт"])
        if (START + timedelta(days=day)).weekday() == 4
        else diary_entry(day, craving=2)
        for day in range(21)
    ]

    for prediction in predict(entries)["predictions"]:
        assert set(prediction) == {"kind", "statement", "strategy", "strength"}
        assert prediction["kind"] in tuning.KINDS
        assert isinstance(prediction["statement"], str) and prediction["statement"]
        assert isinstance(prediction["strategy"], str) and prediction["strategy"]


# The backend forwards rows it already has rather than picking them apart
# first, so fields this service does not read must be tolerated.
def test_extra_fields_on_a_forwarded_row_are_tolerated():
    entry = diary_entry(0)
    entry["mood"] = 3
    entry["usedToday"] = False
    entry["note"] = "лично"

    response = client.post("/predict-risk", json={"diary": [entry]})

    assert response.status_code == 200


def test_a_malformed_entry_is_refused_rather_than_guessed_at():
    response = client.post(
        "/predict-risk",
        json={"diary": [{"entryDate": "not a date", "craving": 3}]},
    )

    assert response.status_code == 422


# Stateless: two identical requests get identical answers.
def test_the_service_remembers_nothing_between_requests():
    entries = [diary_entry(day, craving=day % 5) for day in range(21)]

    assert predict(entries) == predict(entries)
