"""POST /generate-plan — the contract the C# backend calls.

Selection is covered in test_planning.py. What matters here is the wire shape:
the scored assessment the backend forwards, and a plan it can fan out into
action_plans and action_plan_tasks rows.
"""

import pytest
from fastapi.testclient import TestClient

from app import plan_templates as templates
from app import scoring_config as scoring
from app.main import app

client = TestClient(app)

# A breakdown in exactly the shape POST /score-risk returns.
BREAKDOWN = {
    scoring.SUBSTANCE_USE_FREQUENCY: {
        "answered": 2,
        "rawScore": 6,
        "maxScore": 6,
        "ratio": 1.0,
        "configuredWeight": 0.30,
        "effectiveWeight": 0.30,
        "contribution": 30.0,
    },
    scoring.SCHOOL_PROBLEMS: {"answered": 0, "ratio": None},
}


def generate(level: str, mode: str = templates.MODE_PROBLEM, breakdown=BREAKDOWN):
    return client.post(
        "/generate-plan",
        json={"level": level, "mode": mode, "breakdown": breakdown},
    )


def test_a_plan_comes_back_with_a_title_and_tasks():
    response = generate(scoring.LEVEL_MODERATE)

    assert response.status_code == 200

    body = response.json()

    assert set(body) == {"title", "level", "mode", "days", "tasks"}
    assert body["title"].strip()
    assert body["level"] == scoring.LEVEL_MODERATE
    assert body["mode"] == templates.MODE_PROBLEM
    assert body["days"] == templates.PLAN_DAYS
    assert body["tasks"]


def test_every_task_carries_what_the_backend_needs_to_store_it():
    tasks = generate(scoring.LEVEL_HIGH).json()["tasks"]

    for task in tasks:
        assert set(task) == {
            "templateId",
            "title",
            "description",
            "tag",
            "dimension",
            "dayOffset",
        }
        assert task["title"].strip()
        assert isinstance(task["dayOffset"], int)


# The spec's completion check, at the endpoint.
def test_low_moderate_and_high_produce_visibly_different_plans():
    plans = {
        level: [task["title"] for task in generate(level).json()["tasks"]]
        for level in scoring.LEVELS
    }

    assert plans[scoring.LEVEL_LOW] != plans[scoring.LEVEL_MODERATE]
    assert plans[scoring.LEVEL_MODERATE] != plans[scoring.LEVEL_HIGH]
    assert plans[scoring.LEVEL_LOW] != plans[scoring.LEVEL_HIGH]


@pytest.mark.parametrize("mode", templates.MODES)
def test_every_mode_gets_a_plan_at_every_level(mode):
    for level in scoring.LEVELS:
        body = generate(level, mode).json()

        assert len(body["tasks"]) == templates.TASKS_PER_LEVEL[level]


def test_the_full_breakdown_from_scoring_is_accepted_unaltered():
    """The backend forwards what /score-risk returned rather than reshaping it."""
    assert generate(scoring.LEVEL_MODERATE, breakdown=BREAKDOWN).status_code == 200


def test_a_plan_can_be_generated_without_a_breakdown():
    response = client.post(
        "/generate-plan", json={"level": scoring.LEVEL_LOW, "mode": templates.MODE_PROBLEM}
    )

    assert response.status_code == 200
    assert response.json()["tasks"]


def test_the_same_request_twice_returns_the_same_plan():
    """Deterministic and stateless: no history, no drift between calls."""
    assert generate(scoring.LEVEL_HIGH).json() == generate(scoring.LEVEL_HIGH).json()


def test_nothing_is_remembered_between_calls():
    generate(scoring.LEVEL_HIGH, templates.MODE_PARENT)

    # A plan for a different person is unaffected by the one just generated.
    assert generate(scoring.LEVEL_LOW).json()["level"] == scoring.LEVEL_LOW
    assert app.state.settings.database_url is None


# ---------------------------------------------------------------------------
# Requests that cannot produce a plan
# ---------------------------------------------------------------------------


def test_an_unknown_level_is_refused():
    response = generate("catastrophic")

    assert response.status_code == 422
    assert "not a risk level" in response.json()["detail"]


def test_an_unscored_assessment_has_no_plan():
    """A pending assessment has no level, so there is nothing to plan from."""
    assert generate("pending").status_code == 422


def test_an_unknown_mode_is_refused():
    assert generate(scoring.LEVEL_LOW, mode="sibling").status_code == 422


def test_a_request_missing_level_or_mode_is_refused():
    assert client.post("/generate-plan", json={"mode": templates.MODE_PROBLEM}).status_code == 422
    assert client.post("/generate-plan", json={"level": scoring.LEVEL_LOW}).status_code == 422


def test_a_malformed_breakdown_entry_does_not_take_the_service_down():
    response = client.post(
        "/generate-plan",
        json={
            "level": scoring.LEVEL_LOW,
            "mode": templates.MODE_PROBLEM,
            "breakdown": {scoring.MENTAL_STATE: {"ratio": None, "unexpected": "field"}},
        },
    )

    assert response.status_code == 200
