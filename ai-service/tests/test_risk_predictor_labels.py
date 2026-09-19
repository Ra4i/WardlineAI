"""app.risk_predictor_labels.build_features against small, hand-picked
histories — the pure arithmetic training and inference both share, tested
independently of any trained model. What a real trained pipeline does with
these numbers is test_predict_risk_ml_endpoint.py's job.
"""

from app.risk_predictor_labels import FEATURE_NAMES, build_features, feature_vector


def test_a_flat_history_has_zero_trend_and_the_flat_value_as_its_mean():
    features = build_features(
        craving=[3, 3, 3, 3],
        mood=[6, 6, 6, 6],
        used_today=[False, False, False, False],
        emotion_tags=["neutral", "neutral"],
        completed=[True, True],
    )

    assert features["mean_craving"] == 3
    assert features["craving_trend"] == 0.0
    assert features["mean_mood"] == 6
    assert features["mood_trend"] == 0.0
    assert features["used_today_ratio"] == 0.0
    assert features["negative_emotion_ratio"] == 0.0
    assert features["completion_rate"] == 1.0
    assert features["completion_trend"] == 0.0


def test_a_rising_craving_series_has_a_positive_trend():
    features = build_features(
        craving=[1, 2, 3, 4, 5],
        mood=[5, 5, 5, 5, 5],
        used_today=[False] * 5,
        emotion_tags=[],
        completed=[],
    )

    assert features["craving_trend"] > 0


def test_a_falling_craving_series_has_a_negative_trend():
    features = build_features(
        craving=[5, 4, 3, 2, 1],
        mood=[5, 5, 5, 5, 5],
        used_today=[False] * 5,
        emotion_tags=[],
        completed=[],
    )

    assert features["craving_trend"] < 0


def test_missing_chat_history_reads_as_no_negative_emotion_rather_than_refused():
    features = build_features(
        craving=[2, 2], mood=[5, 5], used_today=[False, False], emotion_tags=[], completed=[]
    )

    assert features["negative_emotion_ratio"] == 0.0


def test_missing_task_history_reads_as_an_even_odds_completion_rate():
    features = build_features(
        craving=[2, 2], mood=[5, 5], used_today=[False, False], emotion_tags=[], completed=[]
    )

    assert features["completion_rate"] == 0.5


def test_all_negative_emotion_tags_yield_a_ratio_of_one():
    features = build_features(
        craving=[2, 2],
        mood=[5, 5],
        used_today=[False, False],
        emotion_tags=["sad", "crisis-risk", "angry"],
        completed=[],
    )

    assert features["negative_emotion_ratio"] == 1.0


def test_feature_vector_orders_columns_to_match_feature_names():
    features = build_features(
        craving=[1, 2, 3],
        mood=[4, 5, 6],
        used_today=[True, False, True],
        emotion_tags=["sad"],
        completed=[True],
    )

    vector = feature_vector(features)

    assert vector == [features[name] for name in FEATURE_NAMES]
    assert len(vector) == len(FEATURE_NAMES)
