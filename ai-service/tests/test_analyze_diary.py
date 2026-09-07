"""POST /analyze-diary: the wire contract the C# backend depends on.

What a given history yields is tested in test_insights, against the method
itself. What is tested here is the endpoint around it — the field names the
backend sends and reads, that the entries come from the request rather than a
database, and that a batch too small to say anything about comes back as a
result rather than an error.
"""

from datetime import date, timedelta

from fastapi.testclient import TestClient

from app import insight_config as tuning
from app.main import app

client = TestClient(app)

# A Monday, so weekday arithmetic reads the way it is written.
START = date(2026, 3, 2)


def wire_entry(day: int, craving: int = 3, mood: int = 3, **extra: object) -> dict:
    """One entry in exactly the shape DiaryEntryResponse puts on the wire."""
    return {
        "entryId": f"00000000-0000-0000-0000-{day:012d}",
        "entryDate": (START + timedelta(days=day)).isoformat(),
        "mood": mood,
        "craving": craving,
        "usedToday": False,
        "triggers": [],
        "whatHelped": [],
        "note": None,
        "isEditable": False,
        "createdAt": "2026-03-02T20:00:00+00:00",
        "updatedAt": "2026-03-02T20:00:00+00:00",
        **extra,
    }


def analyse(entries: list[dict]) -> dict:
    response = client.post("/analyze-diary", json={"entries": entries})

    assert response.status_code == 200

    return response.json()


def test_a_fresh_diary_comes_back_as_not_enough_data():
    body = analyse([])

    assert body["status"] == tuning.STATUS_NOT_ENOUGH_DATA
    assert body["entryCount"] == 0
    assert body["minimumEntries"] == tuning.MINIMUM_ENTRIES
    assert body["insights"] == []


# The task's verification case, end to end through the endpoint: three weeks in
# which Fridays run high must produce a matching insight.
def test_three_weeks_with_an_obvious_pattern_yields_a_matching_insight():
    entries = [
        wire_entry(day, craving=8 if (START + timedelta(days=day)).weekday() == 4 else 2)
        for day in range(21)
    ]

    body = analyse(entries)

    assert body["status"] == tuning.STATUS_OK
    assert body["entryCount"] == 21

    spike = [insight for insight in body["insights"] if insight["kind"] == tuning.KIND_CRAVING_DAY]

    assert len(spike) == 1
    assert "петък" in spike[0]["statement"]
    assert spike[0]["strategy"]


# Enough diary to look at, and nothing in it. Distinct from "not enough data",
# and the client says something different for each.
def test_a_long_flat_diary_is_analysed_and_yields_nothing():
    body = analyse([wire_entry(day) for day in range(21)])

    assert body["status"] == tuning.STATUS_OK
    assert body["insights"] == []


# The backend forwards rows whole rather than picking them apart first, so the
# fields this service does not read must be tolerated rather than rejected.
def test_the_whole_stored_row_is_accepted():
    body = analyse([wire_entry(day) for day in range(tuning.MINIMUM_ENTRIES)])

    assert body["status"] == tuning.STATUS_OK


# The note is the diary's free-text half and is deliberately never analysed —
# the patterns are built on the tags beside it. Sending one changes nothing.
def test_the_note_is_carried_but_not_analysed():
    plain = [wire_entry(day) for day in range(21)]
    noted = [
        wire_entry(day, note="петък пак беше тежък, мисля постоянно за това") for day in range(21)
    ]

    assert analyse(plain) == analyse(noted)


def test_every_insight_has_the_shape_the_backend_stores():
    entries = [
        wire_entry(day, craving=8 if (START + timedelta(days=day)).weekday() == 4 else 2)
        for day in range(21)
    ]

    for insight in analyse(entries)["insights"]:
        assert set(insight) == {"kind", "statement", "strategy", "strength"}
        assert insight["kind"] in tuning.KINDS
        assert isinstance(insight["statement"], str) and insight["statement"]
        assert isinstance(insight["strategy"], str) and insight["strategy"]


def test_a_malformed_entry_is_refused_rather_than_guessed_at():
    response = client.post(
        "/analyze-diary",
        json={
            "entries": [{"entryDate": "not a date", "mood": 3, "craving": 3, "usedToday": False}]
        },
    )

    assert response.status_code == 422


# The service is stateless: two identical requests get identical answers, and
# nothing about the first is remembered when the second arrives.
def test_the_service_remembers_nothing_between_requests():
    entries = [wire_entry(day, craving=day % 5) for day in range(21)]

    assert analyse(entries) == analyse(entries)
