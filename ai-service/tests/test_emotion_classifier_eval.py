"""Evaluates the trained artifact (models/emotion_classifier.joblib) against
the exact held-out test split train_emotion_classifier.py itself reports on
— split_dataset is deterministic (fixed RANDOM_STATE), so this reproduces
the same rows without retraining anything here.

What it checks is that the model reaches its own training data's crisis rows.
Since the three tiers, "reaches" means the soft tier or above, not a
crisis-risk tag: the tag is reserved for the full tier now, so tag recall here
would measure the wrong thing. The authoritative gate for the whole system is
tests/test_emotion_eval_sets.py, on sets the model never saw at all.

Known limitation, not asserted here because it is not yet fixed: the full
tier can still fire on an ordinary *statement*. On this split "Взех колата на
сервиз тази сутрин." (a neutral row) reaches it, because the crisis rows are
where "взех" occurs ("Взех повече хапчета", "Взех шепа хапчета") and "тази"
with it. The benign evaluation set is all questions, so it does not cover
this; covering it needs more neutral statements of that shape in
training/dataset.py.
"""

import pytest
from sklearn.metrics import classification_report

from app.emotion_classifier import EmotionClassifier
from app.emotion_labels import CRISIS_RISK_TAG, CRISIS_TIER_NONE, EMOTION_TAGS
from training.train_emotion_classifier import MINIMUM_CRISIS_RECALL, load_dataset, split_dataset


@pytest.fixture(scope="module")
def classifier() -> EmotionClassifier:
    return EmotionClassifier()


@pytest.fixture(scope="module")
def test_split() -> tuple[list[str], list[str]]:
    texts, labels = load_dataset()
    _train, test = split_dataset(texts, labels)

    return test


@pytest.fixture(scope="module")
def predictions(
    classifier: EmotionClassifier, test_split: tuple[list[str], list[str]]
) -> list[str]:
    test_texts, _test_labels = test_split

    return [classifier.classify(text).tag for text in test_texts]


def test_every_crisis_row_reaches_at_least_the_soft_tier(
    classifier: EmotionClassifier, test_split: tuple[list[str], list[str]]
):
    test_texts, test_labels = test_split

    crisis_rows = [
        text
        for text, label in zip(test_texts, test_labels, strict=True)
        if label == CRISIS_RISK_TAG
    ]
    reached = [
        text for text in crisis_rows if classifier.classify(text).crisis_tier != CRISIS_TIER_NONE
    ]

    assert len(reached) / len(crisis_rows) >= MINIMUM_CRISIS_RECALL


def test_every_tag_in_the_taxonomy_gets_a_score(
    predictions: list[str], test_split: tuple[list[str], list[str]]
):
    _test_texts, test_labels = test_split

    report = classification_report(
        test_labels, predictions, labels=list(EMOTION_TAGS), output_dict=True, zero_division=0
    )

    for tag in EMOTION_TAGS:
        assert tag in report
        assert 0.0 <= report[tag]["precision"] <= 1.0
        assert 0.0 <= report[tag]["recall"] <= 1.0
        assert 0.0 <= report[tag]["f1-score"] <= 1.0


def test_every_prediction_is_a_tag_from_the_fixed_taxonomy(predictions: list[str]):
    assert predictions
    assert all(tag in EMOTION_TAGS for tag in predictions)


def test_the_test_split_has_enough_crisis_risk_examples_to_mean_something(
    test_split: tuple[list[str], list[str]],
):
    _test_texts, test_labels = test_split

    crisis_count = test_labels.count(CRISIS_RISK_TAG)

    assert crisis_count >= 5
