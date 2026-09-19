"""POST /predict-risk-ml: the wire contract around the trained risk
predictor.

What the model gets right on held-out synthetic data is
test_risk_predictor_metrics.py's job; what this file checks is the endpoint
itself — the response shape, that a bundle too thin to score from comes back
as a clearly distinct "not enough data" shape rather than a guess, and that a
rich synthetic history comes back with a valid category and a non-empty
strategy — the same split test_classify_emotion_endpoint.py keeps from
test_emotion_classifier_eval.py.
"""

from datetime import date, timedelta

from fastapi.testclient import TestClient

from app.main import app
from app.risk_predictor_labels import (
    MINIMUM_DIARY_DAYS,
    RISK_CATEGORIES,
    STATUS_NOT_ENOUGH_DATA,
    STATUS_OK,
)
from training.generate_synthetic_risk_data import WINDOW_DAYS, generate_dataset

client = TestClient(app)

# A Monday, so nothing about the date arithmetic below is meaningful — this
# predictor, unlike the rule-based one, has no weekday-specific logic.
START = date(2026, 3, 2)


def diary_entry(day: int, mood: int = 5, craving: int = 2, used_today: bool = False) -> dict:
    return {
        "entryDate": (START + timedelta(days=day)).isoformat(),
        "mood": mood,
        "craving": craving,
        "usedToday": used_today,
    }


def chat_signal(day: int, emotion_tag: str) -> dict:
    return {"entryDate": (START + timedelta(days=day)).isoformat(), "emotionTag": emotion_tag}


def task_signal(day: int, completed: bool) -> dict:
    return {"entryDate": (START + timedelta(days=day)).isoformat(), "completed": completed}


def predict(
    diary: list[dict], chat: list[dict] | None = None, tasks: list[dict] | None = None
) -> dict:
    response = client.post(
        "/predict-risk-ml",
        json={"diary": diary, "chat": chat or [], "tasks": tasks or []},
    )

    assert response.status_code == 200

    return response.json()


def _synthetic_request(seed: int) -> dict:
    """One synthetic history, in exactly the shape the backend would send —
    reuses the same generator training/train_risk_predictor.py trains on, so
    this exercises the endpoint against realistic, richly-signaled input
    rather than a hand-picked example."""
    history = generate_dataset(n_samples=1, seed=seed)[0]

    diary = [
        diary_entry(
            day,
            mood=history.mood[day],
            craving=history.craving[day],
            used_today=history.used_today[day],
        )
        for day in range(WINDOW_DAYS)
    ]
    chat = [chat_signal(day, history.emotion_tags[day]) for day in range(WINDOW_DAYS)]
    tasks = [task_signal(day, history.completed[day]) for day in range(WINDOW_DAYS)]

    return {"diary": diary, "chat": chat, "tasks": tasks}


def test_an_empty_bundle_comes_back_as_not_enough_data():
    body = predict(diary=[])

    assert body["status"] == STATUS_NOT_ENOUGH_DATA
    assert body["daysProvided"] == 0
    assert body["minimumDays"] == MINIMUM_DIARY_DAYS
    assert "prediction" not in body
    assert "confidence" not in body
    assert "strategy" not in body


def test_a_sparse_diary_below_the_minimum_comes_back_as_not_enough_data():
    entries = [diary_entry(day, craving=day) for day in range(MINIMUM_DIARY_DAYS - 1)]

    body = predict(entries)

    assert body["status"] == STATUS_NOT_ENOUGH_DATA
    assert body["daysProvided"] == MINIMUM_DIARY_DAYS - 1
    assert "prediction" not in body


# A request naming none of the three keys at all is the same as an empty
# bundle — every field is optional.
def test_a_request_with_no_fields_at_all_is_accepted():
    response = client.post("/predict-risk-ml", json={})

    assert response.status_code == 200
    assert response.json()["status"] == STATUS_NOT_ENOUGH_DATA


def test_rich_synthetic_input_yields_a_valid_prediction_and_a_strategy():
    body = predict(**_synthetic_request(seed=1))

    assert body["status"] == STATUS_OK
    assert body["daysProvided"] == WINDOW_DAYS
    assert body["prediction"] in RISK_CATEGORIES
    assert isinstance(body["confidence"], float)
    assert 0.0 <= body["confidence"] <= 1.0
    assert isinstance(body["strategy"], str) and body["strategy"]


def test_several_rich_synthetic_bundles_all_yield_valid_predictions():
    for seed in range(5):
        body = predict(**_synthetic_request(seed=seed))

        assert body["status"] == STATUS_OK
        assert body["prediction"] in RISK_CATEGORIES
        assert body["strategy"]


# Chat and task history are optional even once the diary alone clears the
# minimum — a person with no chat or task history yet still gets an
# assessment built on the diary alone (see app/risk_predictor_labels.build_features).
def test_diary_alone_without_chat_or_tasks_still_yields_a_prediction():
    entries = [diary_entry(day, mood=6, craving=3) for day in range(WINDOW_DAYS)]

    body = predict(entries)

    assert body["status"] == STATUS_OK
    assert body["prediction"] in RISK_CATEGORIES


# The backend forwards rows it already has rather than picking them apart
# first, so fields this service does not read must be tolerated.
def test_extra_fields_on_a_forwarded_row_are_tolerated():
    entry = diary_entry(0)
    entry["triggers"] = ["стрес"]
    entry["note"] = "лично"

    response = client.post("/predict-risk-ml", json={"diary": [entry]})

    assert response.status_code == 200


def test_a_malformed_entry_is_refused_rather_than_guessed_at():
    response = client.post(
        "/predict-risk-ml",
        json={"diary": [{"entryDate": "not a date", "mood": 5, "craving": 3, "usedToday": False}]},
    )

    assert response.status_code == 422


def test_a_missing_required_diary_field_is_refused():
    response = client.post(
        "/predict-risk-ml",
        json={"diary": [{"entryDate": START.isoformat(), "craving": 3, "usedToday": False}]},
    )

    assert response.status_code == 422


# Stateless: two identical requests get identical answers.
def test_the_service_remembers_nothing_between_requests():
    request = _synthetic_request(seed=7)

    assert predict(**request) == predict(**request)


def test_predict_risk_ml_holds_no_database_credentials():
    predict(**_synthetic_request(seed=2))

    assert app.state.settings.database_url is None
