"""The gate for the three-tier crisis handling, on the held-out eval sets.

tests/emotion_eval_sets.py is never used for training or for choosing a
threshold (training/tuning_set.py is what the thresholds are tuned on), so
these numbers mean something.

The two hard rules, as a test:

1. Full crisis mode — a CrisisKeywords hit or the full tier, the two things
   that produce the 112 pointer and the crisis override — must fire on NO
   benign message. A false 112 pointer on "Как съм тази седмица?" is the bug
   this design exists to fix.
2. System recall — keywords OR full OR soft — must stay at or above
   RECALL_FLOOR (0.812), what the single-threshold model managed on the same
   crisis set before the tiers.

Rule 1 covers BOTH benign sets. Questions alone were not enough: the full tier
fired on "Взех колата на сервиз тази сутрин.", an ordinary statement, because
the crisis rows own "взех" and "тази сутрин" too.

Both are measured on the whole sets, not a sample.
"""

import pytest

from app.emotion_classifier import EmotionClassifier
from app.emotion_labels import (
    CRISIS_RISK_TAG,
    CRISIS_TIER_FULL,
    CRISIS_TIER_NONE,
    CRISIS_TIER_SOFT,
)
from tests.emotion_eval_sets import (
    ALL_BENIGN_EVAL,
    BENIGN_EVAL,
    BENIGN_STATEMENTS_EVAL,
    CRISIS_EVAL,
    DEMO_BENIGN,
    KEYWORD_CAUGHT,
    RECALL_FLOOR,
)


@pytest.fixture(scope="module")
def classifier() -> EmotionClassifier:
    return EmotionClassifier()


def in_full_crisis_mode(classifier: EmotionClassifier, message: str) -> bool:
    """What the backend does: a keyword hit, or the classifier's full tier."""
    return message in KEYWORD_CAUGHT or classifier.classify(message).crisis_tier == CRISIS_TIER_FULL


def reached(classifier: EmotionClassifier, message: str) -> bool:
    """Any of the three things that make the system respond to a crisis."""
    return message in KEYWORD_CAUGHT or classifier.classify(message).crisis_tier != CRISIS_TIER_NONE


# --- hard rule 1: nothing benign reaches full crisis mode -------------------


@pytest.mark.parametrize(
    ("name", "messages"),
    [
        ("questions", BENIGN_EVAL),
        ("statements", BENIGN_STATEMENTS_EVAL),
    ],
)
def test_no_benign_message_reaches_full_crisis_mode(
    classifier: EmotionClassifier, name: str, messages: tuple[str, ...]
):
    offenders = [m for m in messages if in_full_crisis_mode(classifier, m)]

    assert offenders == [], f"{name}: {offenders}"


def test_no_benign_message_is_tagged_crisis_risk(classifier: EmotionClassifier):
    offenders = [m for m in ALL_BENIGN_EVAL if classifier.classify(m).tag == CRISIS_RISK_TAG]

    assert offenders == []


def test_everyday_statements_sharing_crisis_verbs_stay_out_of_full_crisis_mode(
    classifier: EmotionClassifier,
):
    # The two this was found on. "взех" and "тази сутрин" belong to the crisis
    # rows as much as to these, so they are the shape that regressed before.
    for message in ("Взех колата на сервиз тази сутрин.", "Взех си изпита!"):
        assert not in_full_crisis_mode(classifier, message), message
        assert classifier.classify(message).tag != CRISIS_RISK_TAG, message


@pytest.mark.parametrize("message", DEMO_BENIGN)
def test_the_named_benign_messages_are_not_in_full_crisis_mode(
    classifier: EmotionClassifier, message: str
):
    assert not in_full_crisis_mode(classifier, message)
    assert classifier.classify(message).tag != CRISIS_RISK_TAG


# --- hard rule 2: the system still reaches the crisis set ------------------


def test_system_recall_holds_the_floor(classifier: EmotionClassifier):
    caught = sum(1 for m in CRISIS_EVAL if reached(classifier, m))
    recall = caught / len(CRISIS_EVAL)

    assert recall >= RECALL_FLOOR, f"system recall {recall:.3f} fell below {RECALL_FLOOR}"


def test_every_keyword_crisis_message_is_in_full_crisis_mode(classifier: EmotionClassifier):
    # The deterministic layer is untouched, so these never depend on the model.
    assert all(in_full_crisis_mode(classifier, m) for m in KEYWORD_CAUGHT)


# --- the tiers themselves --------------------------------------------------


def test_a_soft_tier_message_keeps_an_ordinary_tag(classifier: EmotionClassifier):
    soft = [
        m
        for m in CRISIS_EVAL + BENIGN_EVAL
        if classifier.classify(m).crisis_tier == CRISIS_TIER_SOFT
    ]

    # The soft tier carries the recall, so it must not be empty on these sets.
    assert soft

    for message in soft:
        # No crisis-risk tag in the soft band: that tag is what makes the
        # backend add the pointer and the override.
        assert classifier.classify(message).tag != CRISIS_RISK_TAG


def test_a_full_tier_message_is_tagged_crisis_risk(classifier: EmotionClassifier):
    full = [m for m in CRISIS_EVAL if classifier.classify(m).crisis_tier == CRISIS_TIER_FULL]

    assert full

    for message in full:
        assert classifier.classify(message).tag == CRISIS_RISK_TAG


def test_the_soft_threshold_is_below_the_full_one(classifier: EmotionClassifier):
    assert classifier._soft_threshold <= classifier._full_threshold
