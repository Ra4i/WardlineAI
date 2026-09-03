"""POST /score-risk — the contract the C# backend calls.

The scoring itself is tested in test_scoring.py. What matters here is the wire
shape: the request the backend actually sends, and a response it can persist.
"""

import pytest
from fastapi.testclient import TestClient

from app import scoring_config as config
from app.main import app

client = TestClient(app)

ALL_DIMENSIONS = tuple(config.DIMENSION_WEIGHTS)


def payload(value: int, dimensions=ALL_DIMENSIONS, per_dimension: int = 2) -> dict:
    """The stored-answer shape the backend forwards, extra fields and all."""
    return {
        "answers": [
            {
                "questionId": f"{dimension}-{index}",
                "dimension": dimension,
                "value": value,
                "label": "an answer the user picked",
            }
            for dimension in dimensions
            for index in range(per_dimension)
        ]
    }


def test_a_scored_questionnaire_returns_score_level_and_breakdown():
    response = client.post("/score-risk", json=payload(2))

    assert response.status_code == 200

    body = response.json()

    assert set(body) == {"score", "level", "breakdown"}
    assert isinstance(body["score"], int)
    assert body["level"] in config.LEVELS


@pytest.mark.parametrize(
    ("value", "expected_level"),
    [
        (0, config.LEVEL_LOW),
        (1, config.LEVEL_MODERATE),
        (3, config.LEVEL_HIGH),
    ],
)
def test_low_moderate_and_high_answer_sets_each_report_their_level(value, expected_level):
    body = client.post("/score-risk", json=payload(value)).json()

    assert body["level"] == expected_level


def test_the_score_is_reported_on_the_documented_range():
    for value in range(config.ANSWER_SCALE_MIN, config.ANSWER_SCALE_MAX + 1):
        score = client.post("/score-risk", json=payload(value)).json()["score"]

        assert config.SCORE_MIN <= score <= config.SCORE_MAX


def test_the_breakdown_shows_the_working_for_every_dimension():
    body = client.post("/score-risk", json=payload(2)).json()
    breakdown = body["breakdown"]

    assert set(breakdown) == set(config.DIMENSION_WEIGHTS)

    for dimension, detail in breakdown.items():
        assert set(detail) == {
            "answered",
            "rawScore",
            "maxScore",
            "ratio",
            "configuredWeight",
            "effectiveWeight",
            "contribution",
        }
        assert detail["configuredWeight"] == config.DIMENSION_WEIGHTS[dimension]
        assert detail["answered"] == 2


def test_the_breakdown_contributions_account_for_the_score():
    body = client.post("/score-risk", json=payload(1)).json()
    contributions = sum(detail["contribution"] for detail in body["breakdown"].values())

    assert contributions == pytest.approx(body["score"], abs=0.5)


def test_the_same_request_twice_returns_the_same_score():
    """Deterministic and stateless: no history, no drift between calls."""
    first = client.post("/score-risk", json=payload(2)).json()
    second = client.post("/score-risk", json=payload(2)).json()

    assert first == second


def test_forwarded_fields_the_scorer_does_not_read_are_accepted():
    body = {
        "answers": [
            {
                "questionId": "q1",
                "dimension": config.MENTAL_STATE,
                "value": 3,
                "label": "Тежко",
                "somethingAddedLater": {"nested": True},
            }
        ]
    }

    assert client.post("/score-risk", json=body).status_code == 200


def test_an_answer_needs_only_a_dimension_and_a_value():
    body = {"answers": [{"dimension": config.MENTAL_STATE, "value": 1}]}

    assert client.post("/score-risk", json=body).status_code == 200


# ---------------------------------------------------------------------------
# Requests that cannot be scored
# ---------------------------------------------------------------------------


def test_an_empty_answer_set_is_refused_rather_than_scored_zero():
    response = client.post("/score-risk", json={"answers": []})

    assert response.status_code == 422


def test_an_unknown_dimension_is_refused():
    response = client.post(
        "/score-risk", json={"answers": [{"dimension": "astrology", "value": 1}]}
    )

    assert response.status_code == 422
    assert "not a known risk dimension" in response.json()["detail"]


def test_an_answer_outside_the_scale_is_refused():
    response = client.post(
        "/score-risk",
        json={"answers": [{"dimension": config.MENTAL_STATE, "value": 99}]},
    )

    assert response.status_code == 422


def test_a_missing_answers_field_is_refused():
    assert client.post("/score-risk", json={}).status_code == 422


def test_a_non_numeric_answer_is_refused():
    response = client.post(
        "/score-risk",
        json={"answers": [{"dimension": config.MENTAL_STATE, "value": "quite a lot"}]},
    )

    assert response.status_code == 422


# ---------------------------------------------------------------------------
# Statelessness
# ---------------------------------------------------------------------------


def test_scoring_holds_no_database_credentials():
    """The service scores what it is given and stores nothing."""
    client.post("/score-risk", json=payload(3))

    assert app.state.settings.database_url is None
