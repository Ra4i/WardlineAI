"""POST /adapt-tasks — the contract the C# backend's nightly job calls.

The method is covered in test_adaptation.py. What matters here is the wire
shape: the completion history the backend forwards, and a batch it can append
to the active plan as new action_plan_tasks rows.
"""

from fastapi.testclient import TestClient

from app import adaptation_config as tuning
from app import plan_templates as templates
from app import risk_taxonomy as taxonomy
from app.main import app

client = TestClient(app)


def record(template_id: str, tag: str, completed: bool) -> dict[str, object]:
    return {"templateId": template_id, "tag": tag, "completed": completed}


# A fortnight of doing what the plan asked, in the shape the backend sends.
KEEPING_UP = [
    record("write-three-lines", templates.TAG_REFLECTION, True),
    record("change-your-route", templates.TAG_ENVIRONMENT, True),
    record("talk-to-one-person", templates.TAG_CONNECTION, True),
    record("move-20-minutes", templates.TAG_BODY, True),
]

# The same tasks, mostly missed.
FALLING_BEHIND = [
    record("write-three-lines", templates.TAG_REFLECTION, True),
    record("change-your-route", templates.TAG_ENVIRONMENT, False),
    record("talk-to-one-person", templates.TAG_CONNECTION, False),
    record("move-20-minutes", templates.TAG_BODY, False),
]


def adapt(history, level=taxonomy.LEVEL_MODERATE, mode=templates.MODE_PROBLEM, **extra):
    return client.post(
        "/adapt-tasks",
        json={"level": level, "mode": mode, "history": history, **extra},
    )


def test_a_batch_comes_back_with_the_direction_that_produced_it():
    response = adapt(KEEPING_UP)

    assert response.status_code == 200

    body = response.json()

    assert set(body) == {
        "level",
        "mode",
        "direction",
        "completionRate",
        "targetEffort",
        "managedEffort",
        "tasks",
    }
    assert body["level"] == taxonomy.LEVEL_MODERATE
    assert body["mode"] == templates.MODE_PROBLEM
    assert body["direction"] in tuning.DIRECTIONS
    assert body["completionRate"] == 1.0
    assert body["tasks"]


def test_every_task_carries_what_the_backend_needs_to_store_it():
    for task in adapt(KEEPING_UP).json()["tasks"]:
        assert set(task) == {
            "templateId",
            "title",
            "description",
            "tag",
            "dimension",
            "effort",
            "dayOffset",
            "repeated",
        }
        assert task["templateId"].strip()
        assert task["title"].strip()
        assert task["description"].strip()
        assert task["tag"] in templates.TAGS
        assert isinstance(task["dayOffset"], int)
        assert isinstance(task["repeated"], bool)


def test_the_two_histories_come_back_as_visibly_different_batches():
    """The spec's completion check, over the wire."""
    strong = adapt(KEEPING_UP).json()
    weak = adapt(FALLING_BEHIND).json()

    assert strong["direction"] == tuning.DIRECTION_ADVANCE
    assert weak["direction"] == tuning.DIRECTION_REINFORCE

    strong_ids = [task["templateId"] for task in strong["tasks"]]
    weak_ids = [task["templateId"] for task in weak["tasks"]]

    assert strong_ids != weak_ids

    strong_effort = sum(task["effort"] for task in strong["tasks"]) / len(strong["tasks"])
    weak_effort = sum(task["effort"] for task in weak["tasks"]) / len(weak["tasks"])

    assert strong_effort > weak_effort


def test_a_plan_with_nothing_done_yet_still_gets_a_batch():
    """An omitted history is the ordinary state of a plan generated an hour ago."""
    response = client.post(
        "/adapt-tasks",
        json={"level": taxonomy.LEVEL_HIGH, "mode": templates.MODE_PARENT},
    )

    assert response.status_code == 200

    body = response.json()

    assert body["completionRate"] is None
    assert body["tasks"]


def test_a_history_the_service_cannot_recognise_still_produces_a_batch():
    """Rows predating this feature carry no template id, and rows can be reworded."""
    anonymous = [{"completed": True}, {"completed": False}, {"completed": True}]

    response = adapt(anonymous)

    assert response.status_code == 200
    assert response.json()["tasks"]


def test_the_caller_can_ask_for_a_single_task():
    assert len(adapt(KEEPING_UP, count=1).json()["tasks"]) == 1


def test_a_batch_of_no_tasks_is_refused_rather_than_returned_empty():
    assert adapt(KEEPING_UP, count=0).status_code == 422


def test_an_unknown_level_or_mode_is_refused():
    """422, not 500: the request is well-formed and simply cannot be adapted."""
    assert adapt(KEEPING_UP, level="catastrophic").status_code == 422
    assert adapt(KEEPING_UP, mode="teacher").status_code == 422


def test_a_history_entry_missing_its_outcome_is_a_bad_request():
    """Whether the task was done is the one field the method cannot do without."""
    response = adapt([{"templateId": "write-three-lines"}])

    assert response.status_code == 422


def test_fields_the_service_does_not_read_are_tolerated():
    """The backend forwards a task row whole rather than picking it apart first."""
    forwarded = [
        {
            "templateId": "write-three-lines",
            "tag": templates.TAG_REFLECTION,
            "completed": True,
            "taskId": "3f9c2b1e-0000-0000-0000-000000000000",
            "title": "Запиши три реда в дневника",
            "dueDate": "2026-09-01",
        }
    ]

    assert adapt(forwarded).status_code == 200


def test_the_diary_extension_point_is_accepted_and_ignored():
    """Wired after TASK-014/015. Until then the backend may send it harmlessly."""
    without = adapt(KEEPING_UP).json()
    with_diary = adapt(KEEPING_UP, diary={"mood": "low"}).json()

    assert with_diary == without


def test_the_same_request_always_produces_the_same_batch():
    """Nothing is stored, so two identical calls cannot diverge."""
    assert adapt(KEEPING_UP).json() == adapt(KEEPING_UP).json()


def test_adapting_does_not_disturb_plan_generation():
    """Both endpoints are stateless; adapting must not change what a plan is."""
    plan = {"level": taxonomy.LEVEL_MODERATE, "mode": templates.MODE_PROBLEM, "breakdown": {}}

    before = client.post("/generate-plan", json=plan).json()
    adapt(KEEPING_UP)
    after = client.post("/generate-plan", json=plan).json()

    assert before == after
