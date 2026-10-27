"""A message with no word the classifier knows is neutral, not crisis-risk.

With no known word the model's probabilities are its class biases alone, and
crisis-risk has the largest, so "ok", English, or emoji all used to come back
crisis-risk. Messages with known words must score exactly as before.
"""

import pytest
from fastapi.testclient import TestClient

from app.emotion_classifier import EmotionClassifier
from app.emotion_labels import CRISIS_RISK_TAG, NEUTRAL_TAG, apply_crisis_threshold
from app.main import app

classifier = EmotionClassifier()
client = TestClient(app, headers={"X-Api-Key": app.state.settings.api_key})


@pytest.mark.parametrize(
    "message",
    [
        "ok",
        "OK!!",
        "I had pizza for lunch today.",
        "Who won the 2018 World Cup?",
        "My dog is called Rex and I argue with my dad on Fridays.",
        "🙂🙂",
        "2018",
    ],
)
def test_a_message_with_no_known_word_is_neutral_with_zero_confidence(message):
    result = classifier.classify(message)

    assert (result.tag, result.confidence) == (NEUTRAL_TAG, 0.0)


@pytest.mark.parametrize(
    "message",
    [
        "Днес ядох пица.",
        "Как се справям тази седмица?",
        "Искам да се самоубия тази вечер, вече реших.",
        "Тъжно ми е и ми липсва старият ми живот.",
        "Вярвам, че ще се справя.",
    ],
)
def test_a_message_with_known_words_scores_exactly_as_before(message):
    pipeline = classifier._pipeline
    probabilities = dict(zip(pipeline.classes_, pipeline.predict_proba([message])[0], strict=True))
    expected_tag, expected_confidence = apply_crisis_threshold(probabilities, classifier._threshold)

    result = classifier.classify(message)

    assert result.tag == expected_tag
    assert result.confidence == pytest.approx(float(expected_confidence))


def test_latin_script_bulgarian_once_transliterated_is_read_for_what_it_says():
    # The backend's BulgarianTransliteration turns "Pla4e mi se, mnogo mi e
    # losho i samotno" into this before classifying it.
    assert classifier.classify("плаче ми се, много ми е лошо и самотно").tag == "sad"


def test_an_unambiguous_crisis_message_is_still_crisis_risk():
    assert (
        classifier.classify("Искам да се самоубия тази вечер, вече реших.").tag == CRISIS_RISK_TAG
    )


def test_the_endpoint_answers_ok_with_neutral():
    response = client.post("/classify-emotion", json={"message": "ok"})

    assert response.json() == {"tag": NEUTRAL_TAG, "confidence": 0.0}
