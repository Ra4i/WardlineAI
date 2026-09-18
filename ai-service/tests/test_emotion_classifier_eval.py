"""Evaluates the trained artifact (models/emotion_classifier.joblib) against
the exact held-out test split train_emotion_classifier.py itself reports on
— split_dataset is deterministic (fixed RANDOM_STATE), so this reproduces
the same rows without retraining anything here.

This is the authoritative gate the training script's own docstring points
to: crisis-risk recall must clear MINIMUM_CRISIS_RECALL on data the model
never saw during training or threshold tuning, not merely look acceptable in
a printout.
"""

import pytest
from sklearn.metrics import classification_report, recall_score

from app.emotion_classifier import EmotionClassifier
from app.emotion_labels import CRISIS_RISK_TAG, EMOTION_TAGS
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

    # Through the same decision rule the endpoint uses — classify(), not a
    # raw argmax — so this evaluates exactly what a caller of
    # /classify-emotion actually receives.
    return [classifier.classify(text).tag for text in test_texts]


def test_crisis_risk_recall_clears_the_documented_minimum(
    predictions: list[str], test_split: tuple[list[str], list[str]]
):
    _test_texts, test_labels = test_split

    recall = recall_score(
        test_labels, predictions, labels=[CRISIS_RISK_TAG], average="micro", zero_division=0
    )

    assert recall >= MINIMUM_CRISIS_RECALL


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


# The test split itself must actually contain crisis-risk examples, or the
# recall assertion above would trivially pass on zero support. Guards
# against a future change to split_dataset or the dataset silently emptying
# this class out of the test slice.
def test_the_test_split_has_enough_crisis_risk_examples_to_mean_something(
    test_split: tuple[list[str], list[str]],
):
    _test_texts, test_labels = test_split

    crisis_count = test_labels.count(CRISIS_RISK_TAG)

    assert crisis_count >= 5
