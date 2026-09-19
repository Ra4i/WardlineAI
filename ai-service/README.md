# WardlineAI AI service

A stateless FastAPI service. Every endpoint takes whatever the C# backend
sends in the request body and returns an answer in the response — nothing
here reads from or writes to a database, and nothing here calls an external
LLM. See `app/main.py` for the full endpoint list; the two ML-backed ones are
described below.

## Trained models

Two endpoints are backed by an artifact trained offline and loaded once at
process startup, never by a live call to an external model:

- **POST /classify-emotion** — `app/emotion_classifier.py`, trained by
  `training/train_emotion_classifier.py` on a small, hand-curated Bulgarian
  dataset (`training/dataset.py`). Tags a message with one of seven emotions.
- **POST /predict-risk-ml** — `app/risk_predictor.py`, trained by
  `training/train_risk_predictor.py` on synthetic data (see **Model
  Limitations** below). Scores a diary/chat/task-completion history as
  `stable`, `elevated_risk` or `high_risk`.

Retrain either with, from this directory:

```
python -m training.train_emotion_classifier
python -m training.train_risk_predictor
```

Each writes its artifact to `models/*.joblib` and a human-readable metrics
companion (`models/emotion_classifier_metrics.txt`,
`models/risk_predictor_metrics.json`) alongside it — read the companion
before trusting a retrained artifact.

There is also an older, separate **POST /predict-risk** endpoint
(`app/risk_prediction.py`) that answers the same kind of question with
hand-tuned statistical correlation rules instead of a trained model. It is
what the C# backend's nightly job calls today; `/predict-risk-ml` is not
wired into that job yet (see `training/train_risk_predictor.py`'s module
docstring).

## Model Limitations

**`models/risk_predictor.joblib` is trained entirely on synthetic data.**
`training/generate_synthetic_risk_data.py` simulates user histories and
labels each one with a hand-written heuristic — rising craving, more
negative emotion late in the window, and a falling task-completion rate read
as elevated or high risk. That heuristic **is** the ground truth this model
was trained on. There is no real user outcome behind any label it produces:
no relapse record, no clinician assessment, nothing a real person ever lived
through.

This is a deliberate simplification to prove the training pipeline end to
end, not a claim that the heuristic is clinically meaningful. Before this
model informs anything a real person sees, it needs retraining on real,
consented, anonymized outcome data — and a review of whether the risk
categories and thresholds it produces even correspond to anything a
clinician would recognize.

`models/emotion_classifier.joblib` does not have this problem — it is
trained on hand-written example messages per tag, not simulated histories —
but its training set is still small (`training/dataset.py`), and its own
caveats are documented in `training/train_emotion_classifier.py`.

## Tests

```
pip install -r requirements-dev.txt
pytest
```
