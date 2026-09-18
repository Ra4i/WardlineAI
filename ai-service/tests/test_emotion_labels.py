"""app/emotion_labels.py: the fixed taxonomy itself, and the crisis-recall
decision rule — both dependency-free pure functions, so these run with no
model loaded at all. What the trained model actually predicts is covered by
test_emotion_classifier.py and test_emotion_classifier_eval.py.
"""

from app.emotion_labels import CRISIS_RISK_TAG, EMOTION_TAGS, apply_crisis_threshold


def test_the_taxonomy_has_exactly_seven_distinct_tags():
    assert len(EMOTION_TAGS) == 7
    assert len(set(EMOTION_TAGS)) == 7


def test_crisis_risk_is_one_of_the_seven_tags():
    assert CRISIS_RISK_TAG in EMOTION_TAGS


def test_a_confident_non_crisis_tag_wins_when_crisis_probability_is_low():
    probabilities = {"neutral": 0.7, "sad": 0.2, CRISIS_RISK_TAG: 0.1}

    tag, confidence = apply_crisis_threshold(probabilities, crisis_threshold=0.3)

    assert tag == "neutral"
    assert confidence == 0.7


# The whole point of the rule: crisis-risk does not need to be the single
# most likely tag, only to clear its own, lower bar.
def test_crisis_risk_wins_even_when_it_is_not_the_single_most_likely_tag():
    probabilities = {"sad": 0.40, "hopeless": 0.35, CRISIS_RISK_TAG: 0.25}

    tag, confidence = apply_crisis_threshold(probabilities, crisis_threshold=0.20)

    assert tag == CRISIS_RISK_TAG
    assert confidence == 0.25


def test_crisis_risk_still_loses_below_its_own_threshold():
    probabilities = {"sad": 0.40, "hopeless": 0.35, CRISIS_RISK_TAG: 0.25}

    tag, _confidence = apply_crisis_threshold(probabilities, crisis_threshold=0.30)

    assert tag == "sad"


def test_a_missing_crisis_key_is_treated_as_zero_probability():
    tag, _confidence = apply_crisis_threshold({"neutral": 1.0}, crisis_threshold=0.1)

    assert tag == "neutral"
