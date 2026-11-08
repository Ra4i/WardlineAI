# WardlineAI AI service

A stateless FastAPI service. Every endpoint takes whatever the C# backend
sends in the request body and returns an answer in the response — nothing
here reads from or writes to a database. The only model it calls over the
network is a local one, in Ollama; nothing is sent to a hosted or paid LLM.
See `app/main.py` for the full endpoint list.

## Companion chat (POST /chat, POST /summarize)

The chat's replies come from **BgGPT 3.0** (INSAIT's Bulgarian-adapted Gemma
3), run locally by Ollama — the `ollama` service in `docker-compose.yml`, or
a native Ollama for a GPU (`LLM_BASE_URL`). The default is the 4B model,
`hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M`; the 12B model
(`hf.co/INSAIT-Institute/BgGPT-Gemma-3-12B-IT-GGUF:Q4_K_M`, 7.3 GB) is a
drop-in upgrade via `LLM_CHAT_MODEL`. Pull a model once:

```
docker compose exec ollama ollama pull hf.co/INSAIT-Institute/BgGPT-Gemma-3-4B-IT-GGUF:Q4_K_M
```

- **`POST /chat`** builds the prompt purely from the request
  (`app/chat_prompts.py`): a short persona prompt (psychologist, or parent
  for parent mode) with the hard limits, a "what you know about this user"
  section rendered from the backend's context with every unknown left out
  (none at all for a parent or friend), the conversation's rolling summary,
  and a crisis section that overrides everything when the message is tagged
  `crisis-risk`. History goes to Ollama as `user`/`assistant` messages after
  the system prompt, and the oldest is trimmed first so the whole prompt
  fits `LLM_NUM_CTX`. The reply streams back as NDJSON (`{"delta"}` lines,
  then `{"done"}`, or `{"error"}` if the stream breaks); a 503 before any
  line means nothing was generated.
- **`POST /summarize`** folds new messages into the previous summary (at
  most `LLM_SUMMARY_MAX_WORDS`, facts only) and returns it. The messages go
  between start and end markers, and the task is restated after them: with
  the transcript last, BgGPT 4B answered its final message or wrote the next
  `Потребител:` line instead. A reply that still does either (a speaker label
  anywhere, or more than one second-person word: a summary is in the third
  person) is refused with a 502 and never returned, so the backend keeps
  those messages in the chat prompt. `tests/summary_fixtures.py` holds the
  model's real replies, rejected and accepted, that the check is tested on.
  The backend stores the summary; this service keeps nothing.
- **Every Ollama request** sets `num_ctx` (8192 — Ollama's default is small,
  and it silently drops the start of a longer prompt), `temperature` (0.4;
  0.2 for summaries), `num_predict` (350; 512 for summaries) and
  `keep_alive` (`30m`), all from `app/config.py`.
- **At startup** the service checks that Ollama is reachable and the model
  pulled, logs a warning naming the fix if not (it never crashes for it),
  and loads the model once with the same options, so the first chat is not
  a cold start.
- Nothing here logs a message, a summary or a context — only model names,
  status codes, token counts and why a summary was refused.

**What this service is not trusted with.** The deterministic safety layer
lives in the backend and runs before this service is called: crisis
keywords get a reviewed reply and the 112 pointer without any model, and a
request for drug dosing, buying, mixing, making, hiding or test-beating
information gets a fixed refusal (`HarmInfoKeywords`). The crisis pointer is
appended to every crisis-flagged reply in code. When this service cannot
answer — Ollama down, the model missing, no first token within the
backend's deadline — the backend's hand-written reply bank
(`backend/WardlineAI.Api/Data/DialogueResponses/*.json`) answers instead.

**Honest limitation.** A 4B model is small: it can get facts wrong, and it
follows its rules well but not perfectly, which is why the layers above
exist. On a CPU it is also slow; see the root README, "Local chat model".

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
hand-tuned statistical correlation rules instead of a trained model. The
C# backend does not call it: its risk prediction job calls `/predict-risk-ml`
(`AiServiceClient.PredictRiskAsync`), and the other endpoints it calls are
`/classify-emotion`, `/chat` and `/summarize`.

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
