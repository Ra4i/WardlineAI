"""Reads the saved metrics companion (models/risk_predictor_metrics.json)
rather than retraining, the same split test_emotion_classifier_eval.py keeps
from train_emotion_classifier.py: this is the authoritative gate that the
committed artifact actually clears the documented floor, not merely that
some run once printed an acceptable number.
"""

import json

from app.risk_predictor_labels import FEATURE_NAMES, RISK_CATEGORIES
from training.train_risk_predictor import (
    METRICS_PATH,
    MINIMUM_TEST_ACCURACY,
    MINIMUM_TEST_F1_MACRO,
)


def _load_metrics() -> dict[str, object]:
    return json.loads(METRICS_PATH.read_text(encoding="utf-8"))


def test_the_metrics_file_exists_and_is_readable():
    metrics = _load_metrics()

    assert isinstance(metrics, dict)


def test_train_and_test_metrics_clear_the_documented_minimum():
    metrics = _load_metrics()

    assert metrics["test_accuracy"] >= MINIMUM_TEST_ACCURACY
    assert metrics["test_f1_macro"] >= MINIMUM_TEST_F1_MACRO
    # Train metrics are reported, not gated — a model that only clears the
    # bar on data it was fit on proves nothing. Sanity-checked as ordinary
    # accuracy/F1 values rather than left unchecked.
    assert 0.0 <= metrics["train_accuracy"] <= 1.0
    assert 0.0 <= metrics["train_f1_macro"] <= 1.0


def test_the_metrics_file_records_the_documented_thresholds():
    metrics = _load_metrics()

    assert metrics["minimum_test_accuracy"] == MINIMUM_TEST_ACCURACY
    assert metrics["minimum_test_f1_macro"] == MINIMUM_TEST_F1_MACRO


def test_the_metrics_file_names_the_feature_set_and_taxonomy_actually_shipped():
    metrics = _load_metrics()

    assert metrics["feature_names"] == list(FEATURE_NAMES)
    assert metrics["labels"] == list(RISK_CATEGORIES)


def test_the_metrics_file_reports_sample_counts_and_a_training_date():
    metrics = _load_metrics()

    assert metrics["n_train_samples"] > 0
    assert metrics["n_test_samples"] > 0
    assert isinstance(metrics["training_date"], str) and metrics["training_date"]


def test_the_metrics_file_names_the_data_as_synthetic_not_real_outcomes():
    metrics = _load_metrics()

    assert "synthetic" in metrics["trained_on"].lower()
