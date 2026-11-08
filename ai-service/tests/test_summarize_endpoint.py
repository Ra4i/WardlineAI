"""POST /summarize — folds new messages into the conversation's rolling summary."""

import pytest
from fastapi.testclient import TestClient

from app.chat_prompts import (
    SUMMARY_TASK,
    TRANSCRIPT_END,
    TRANSCRIPT_START,
    cap_words,
    summary_problem,
)
from tests.fake_ollama import FakeOllama
from tests.summary_fixtures import BAD_SUMMARIES, GOOD_SUMMARIES

MESSAGES = [
    {"role": "user", "content": "Кучето ми се казва Рекс и се карам с баща ми в петък."},
    {"role": "assistant", "content": "Звучи тежко. Какво става в петък?"},
]


def summarize(fake: FakeOllama, **body):
    app = fake.build_app()
    client = TestClient(app, headers={"X-Api-Key": app.state.settings.api_key})
    body.setdefault("messages", MESSAGES)

    return client.post("/summarize", json=body)


def prompt_text(fake: FakeOllama) -> tuple[str, str]:
    messages = fake.last_chat_body()["messages"]
    assert [m["role"] for m in messages] == ["system", "user"]

    return messages[0]["content"], messages[1]["content"]


def test_a_first_summary_is_built_without_a_previous_one():
    fake = FakeOllama(completion="Кучето му е Рекс. Кара се с баща си в петък.")

    response = summarize(fake)

    assert response.status_code == 200
    assert response.json() == {"summary": "Кучето му е Рекс. Кара се с баща си в петък."}
    system, user = prompt_text(fake)
    assert "Нищо измислено" in system
    assert "Предишно резюме:\nняма" in user
    assert "Потребител: Кучето ми се казва Рекс" in user
    assert "Асистент: Звучи тежко." in user


def test_the_previous_summary_is_folded_in():
    fake = FakeOllama(completion="Обновено резюме.")

    response = summarize(fake, previousSummary="Учи в 9 клас.")

    assert response.status_code == 200
    assert response.json()["summary"] == "Обновено резюме."
    _, user = prompt_text(fake)
    assert "Предишно резюме:\nУчи в 9 клас." in user


def test_a_summary_request_sets_num_ctx_and_the_summary_options():
    fake = FakeOllama()

    summarize(fake)

    body = fake.last_chat_body()
    assert body["stream"] is False
    assert body["keep_alive"] == "30m"
    assert body["options"] == {"num_ctx": 8192, "temperature": 0.2, "num_predict": 512}


def test_an_overlong_summary_is_capped_at_the_word_limit():
    fake = FakeOllama(completion=" ".join(["дума"] * 400))

    summary = summarize(fake).json()["summary"]

    assert len(summary.split()) == 200


def test_an_unreachable_model_is_a_503():
    assert summarize(FakeOllama(unreachable=True)).status_code == 503


def test_an_empty_summary_is_refused_rather_than_stored():
    assert summarize(FakeOllama(completion="   ")).status_code == 502


def test_a_batch_too_large_for_num_ctx_is_refused_not_trimmed(monkeypatch):
    monkeypatch.setenv("LLM_NUM_CTX", "1024")
    messages = [{"role": "user", "content": "дълго " * 400}]

    assert summarize(FakeOllama(), messages=messages).status_code == 413


def test_the_transcript_is_marked_off_and_the_task_comes_after_it():
    fake = FakeOllama()

    summarize(fake)

    _, user = prompt_text(fake)
    start, end = user.index(TRANSCRIPT_START), user.index(TRANSCRIPT_END)
    assert start < user.index("Потребител: Кучето ми се казва Рекс") < end
    # The last thing the model reads is what to do, not a message to answer.
    assert user.endswith(SUMMARY_TASK.format(max_words=200))


@pytest.mark.parametrize("reply", BAD_SUMMARIES)
def test_every_real_non_summary_is_rejected(reply):
    assert summary_problem(reply) is not None


@pytest.mark.parametrize("reply", BAD_SUMMARIES)
def test_a_non_summary_is_a_502_and_never_returned(reply):
    response = summarize(FakeOllama(completion=reply))

    assert response.status_code == 502
    assert "summary" not in response.json()


@pytest.mark.parametrize("reply", GOOD_SUMMARIES)
def test_a_real_summary_is_accepted(reply):
    assert summary_problem(reply) is None

    response = summarize(FakeOllama(completion=reply))

    assert response.status_code == 200
    assert response.json() == {"summary": cap_words(reply, 200)}


@pytest.mark.parametrize(
    ("reply", "problem"),
    [
        ("Потребител: Благодаря!", "continues the transcript"),
        ("Учи в 9 клас.\nАсистент: Браво!", "continues the transcript"),
        ("Разбирам те. Можеш да опиташ разходка.", "addresses the user"),
        ("Майка му казва: „Ще се справиш.“ Учи в 9 клас.", None),
        ("Потребителят: учи в 9 клас и има куче Рекс.", None),
    ],
)
def test_the_rules_behind_the_check(reply, problem):
    assert summary_problem(reply) == problem
