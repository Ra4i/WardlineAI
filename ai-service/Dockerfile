FROM python:3.12-slim

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app ./app

# The trained emotion-classifier artifact — see
# training/train_emotion_classifier.py. Not the training/ directory itself:
# training needs scikit-learn's full toolchain and the curated dataset, but
# the running service only ever reads the artifact this step already
# produced, the same way it never ships a training script for any other
# model it uses.
COPY models ./models

EXPOSE 8001

# A host that assigns the port through PORT (Render does) wins; otherwise 8001.
# sh -c so ${PORT:-8001} is expanded, and exec so uvicorn is PID 1 and gets signals.
CMD ["sh", "-c", "exec uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8001}"]
