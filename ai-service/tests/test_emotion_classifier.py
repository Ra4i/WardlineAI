"""EmotionClassifier: loading the trained artifact once, and failing loudly
— never silently falling back to guessing — if it cannot.

What the loaded model actually predicts, and whether it clears the
crisis-risk recall floor, is test_emotion_classifier_eval.py's job. This
file is about the loading contract itself.
"""

from pathlib import Path

import joblib
import pytest
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.linear_model import LogisticRegression
from sklearn.pipeline import Pipeline

from app.emotion_classifier import EmotionClassifier, EmotionClassifierError
from app.emotion_labels import EMOTION_TAGS


def test_a_missing_artifact_fails_loudly_rather_than_falling_back():
    with pytest.raises(EmotionClassifierError):
        EmotionClassifier(model_path=Path("nonexistent") / "emotion_classifier.joblib")


def test_a_malformed_artifact_fails_loudly(tmp_path: Path):
    bad_path = tmp_path / "bad.joblib"
    joblib.dump({"not": "the expected shape"}, bad_path)

    with pytest.raises(EmotionClassifierError):
        EmotionClassifier(model_path=bad_path)


def test_an_artifact_not_even_a_dict_fails_loudly(tmp_path: Path):
    bad_path = tmp_path / "not_a_dict.joblib"
    joblib.dump("just a string", bad_path)

    with pytest.raises(EmotionClassifierError):
        EmotionClassifier(model_path=bad_path)


# A model trained before the taxonomy changed (a tag renamed or added) must
# not be loaded as though nothing happened — its probabilities would be
# meaningless against today's seven tags.
def test_an_artifact_trained_on_a_different_taxonomy_fails_loudly(tmp_path: Path):
    pipeline = Pipeline([("tfidf", TfidfVectorizer()), ("classifier", LogisticRegression())])
    pipeline.fit(["добре съм", "лошо ми е"], ["x", "y"])

    path = tmp_path / "wrong_taxonomy.joblib"
    joblib.dump({"pipeline": pipeline, "crisis_threshold": 0.5, "labels": ["x", "y"]}, path)

    with pytest.raises(EmotionClassifierError):
        EmotionClassifier(model_path=path)


def test_the_real_trained_artifact_loads_and_classifies():
    classifier = EmotionClassifier()

    result = classifier.classify("Искам да се самоубия тази вечер.")

    assert result.tag in EMOTION_TAGS
    assert 0.0 <= result.confidence <= 1.0


def test_the_same_loaded_classifier_answers_deterministically():
    classifier = EmotionClassifier()

    first = classifier.classify("Тревожен съм за утрешния изпит.")
    second = classifier.classify("Тревожен съм за утрешния изпит.")

    assert first == second
