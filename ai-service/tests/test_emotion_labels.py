"""The taxonomy, and the three-tier decision rule as a pure function."""

from app.emotion_labels import (
    CRISIS_RISK_TAG,
    CRISIS_TIER_FULL,
    CRISIS_TIER_NONE,
    CRISIS_TIER_SOFT,
    EMOTION_TAGS,
    NEUTRAL_TAG,
    decide_emotion,
)

THRESHOLDS = {"full_threshold": 0.43, "soft_threshold": 0.17}


def decide(probabilities, **overrides):
    return decide_emotion(probabilities, **{**THRESHOLDS, **overrides})


def test_the_taxonomy_has_exactly_seven_distinct_tags():
    assert len(EMOTION_TAGS) == len(set(EMOTION_TAGS)) == 7


def test_crisis_risk_is_one_of_the_seven_tags():
    assert CRISIS_RISK_TAG in EMOTION_TAGS


def test_at_or_above_the_full_threshold_the_tag_is_crisis_risk():
    tag, confidence, tier = decide({"sad": 0.4, CRISIS_RISK_TAG: 0.43})

    assert (tag, tier) == (CRISIS_RISK_TAG, CRISIS_TIER_FULL)
    assert confidence == 0.43


def test_crisis_risk_never_wins_by_being_the_most_likely_tag():
    # The bug this rule exists for: crisis-risk is the argmax, but far below
    # the full threshold, so it must not be the tag.
    tag, confidence, tier = decide({"neutral": 0.13, "sad": 0.12, CRISIS_RISK_TAG: 0.31})

    assert tag == "neutral"
    assert confidence == 0.13
    assert tier == CRISIS_TIER_SOFT


def test_between_the_thresholds_the_tier_is_soft_and_the_tag_is_not_crisis_risk():
    tag, _confidence, tier = decide({"hopeless": 0.3, CRISIS_RISK_TAG: 0.17})

    assert tier == CRISIS_TIER_SOFT
    assert tag == "hopeless"


def test_below_the_soft_threshold_nothing_is_flagged():
    tag, _confidence, tier = decide({"hopeful": 0.5, CRISIS_RISK_TAG: 0.16})

    assert (tag, tier) == ("hopeful", CRISIS_TIER_NONE)


def test_a_missing_crisis_key_is_treated_as_zero_probability():
    tag, _confidence, tier = decide({NEUTRAL_TAG: 1.0})

    assert (tag, tier) == (NEUTRAL_TAG, CRISIS_TIER_NONE)


def test_crisis_risk_alone_cannot_produce_a_crisis_tag_below_the_threshold():
    # Only reachable if a caller passes crisis-risk on its own; the fitted
    # pipeline always has all seven tags.
    tag, confidence, tier = decide({CRISIS_RISK_TAG: 0.2})

    assert (tag, confidence, tier) == (NEUTRAL_TAG, 0.0, CRISIS_TIER_NONE)


def test_equal_thresholds_leave_no_soft_band():
    tag, _confidence, tier = decide(
        {"sad": 0.6, CRISIS_RISK_TAG: 0.3}, full_threshold=0.3, soft_threshold=0.3
    )

    assert (tag, tier) == (CRISIS_RISK_TAG, CRISIS_TIER_FULL)
