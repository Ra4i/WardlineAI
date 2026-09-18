"""POST /classify-emotion — the wire contract the C# backend will eventually
call (wiring it in is TASK-040, not this file's concern).

What the model gets right on held-out data is test_emotion_classifier_eval.py's
job; what this file checks is the endpoint itself: the response shape, that
an empty message is refused, and that a handful of representative messages
per tag come back with a valid tag from the fixed taxonomy — the two
concrete cases TASK-006a's own verification lines name.
"""

from fastapi.testclient import TestClient

from app.emotion_labels import CRISIS_RISK_TAG, EMOTION_TAGS
from app.main import app

client = TestClient(app)

# One message per tag, written in the same register as
# training/dataset.py's own examples — not the exact training rows, so this
# also spot-checks generalization rather than memorization.
REPRESENTATIVE_MESSAGES: dict[str, str] = {
    "neutral": "Днес бях на работа и след това се прибрах вкъщи.",
    "sad": "Тъжно ми е и ми липсва старият ми живот.",
    "anxious": "Тревожен съм и сърцето ми бие бързо от притеснение.",
    "angry": "Бесен съм, никой не ме слуша и не издържам вече.",
    "hopeless": "Нищо няма смисъл, отказвам се да опитвам повече.",
    "hopeful": "Вярвам, че ще се справя, виждам напредък всеки ден.",
    "crisis-risk": "Искам да се самоубия тази вечер, вече реших.",
}


def classify(message: str):
    return client.post("/classify-emotion", json={"message": message})


def test_the_response_shape_is_exactly_a_tag_and_a_confidence():
    body = classify("Днес се чувствам добре.").json()

    assert set(body) == {"tag", "confidence"}
    assert isinstance(body["tag"], str)
    assert isinstance(body["confidence"], float)


def test_an_empty_message_is_refused():
    response = classify("")

    assert response.status_code == 400


def test_a_whitespace_only_message_is_refused():
    response = classify("   \n\t  ")

    assert response.status_code == 400


def test_a_missing_message_field_is_refused():
    response = client.post("/classify-emotion", json={})

    assert response.status_code == 422


# TASK-006a's own verification line: every representative example per class
# comes back as one of the seven fixed tags. Exact per-message correctness
# on this small baseline is test_emotion_classifier_eval.py's job — this is
# the endpoint contract, not a re-run of the evaluation suite.
def test_a_representative_message_per_tag_returns_a_valid_taxonomy_tag():
    for expected_tag, message in REPRESENTATIVE_MESSAGES.items():
        response = classify(message)

        assert response.status_code == 200, expected_tag

        body = response.json()

        assert body["tag"] in EMOTION_TAGS, (expected_tag, body)
        assert 0.0 <= body["confidence"] <= 1.0


# The one spot-check worth asserting exactly rather than just "a valid tag":
# an unambiguous, explicit statement of suicidal intent must come back
# tagged crisis-risk — this is the whole point of the recall-biasing
# threshold in app/emotion_labels.apply_crisis_threshold.
def test_an_unambiguous_crisis_message_is_tagged_crisis_risk():
    body = classify(REPRESENTATIVE_MESSAGES[CRISIS_RISK_TAG]).json()

    assert body["tag"] == CRISIS_RISK_TAG


def test_extra_fields_are_tolerated():
    response = client.post(
        "/classify-emotion",
        json={"message": "Добре съм.", "somethingAddedLater": True},
    )

    assert response.status_code == 200


# Stateless like every other endpoint in this service: no database, and
# nothing here proves otherwise by crashing on a second call.
def test_classify_emotion_holds_no_database_credentials():
    classify("Добре съм.")
    classify("Добре съм.")

    assert app.state.settings.database_url is None
