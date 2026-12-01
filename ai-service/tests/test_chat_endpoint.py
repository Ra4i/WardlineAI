"""POST /chat — the prompt the AI service builds and sends to Ollama.

Ollama is mocked with httpx.MockTransport (tests/fake_ollama.py), so every
assertion below is about the request exactly as Ollama would receive it.
"""

import json
import logging

import pytest
from fastapi.testclient import TestClient

from app.chat_prompts import (
    CONTEXT_HEADING,
    CRISIS_SECTION,
    PARENT_CRISIS_SECTION,
    SCOPE_HEADING,
    SUMMARY_HEADING,
)
from tests.fake_ollama import FakeOllama

SEEDED_CONTEXT = {
    "mode": "problem",
    "riskLevel": "moderate",
    "pendingTasksToday": ["Разходка 20 минути", "Пиши на приятел"],
    "diaryWeek": {
        "entries": 5,
        "averageMood": 3.2,
        "averageCraving": 4.4,
        "daysUsed": 1,
        "topTriggers": ["стрес", "скука"],
    },
    "insights": ["«стрес» се появява в 4 от 5 записа."],
    "emotionTrend": ["sad", "sad", "neutral"],
    "streakDays": 3,
    "riskPrediction": "elevated_risk",
}


def chat(fake: FakeOllama, **body):
    app = fake.build_app()
    client = TestClient(app, headers={"X-Api-Key": app.state.settings.api_key})
    body.setdefault("messages", [{"role": "user", "content": "Здравей"}])

    return client.post("/chat", json=body)


def ndjson(response) -> list[dict[str, object]]:
    return [json.loads(line) for line in response.text.splitlines() if line.strip()]


def system_prompt(fake: FakeOllama) -> str:
    first = fake.last_chat_body()["messages"][0]
    assert first["role"] == "system"

    return first["content"]


def test_the_reply_streams_as_ndjson_deltas_then_done():
    fake = FakeOllama()

    response = chat(fake)

    assert response.status_code == 200
    assert response.headers["content-type"].startswith("application/x-ndjson")
    assert ndjson(response) == [{"delta": "Здравей"}, {"delta": ", как си?"}, {"done": True}]


def test_every_request_sets_num_ctx_and_the_configured_options():
    fake = FakeOllama()

    chat(fake)

    body = fake.last_chat_body()
    assert body["stream"] is True
    assert body["keep_alive"] == "30m"
    assert body["options"] == {"num_ctx": 8192, "temperature": 0.4, "num_predict": 350}


def test_no_thread_count_is_sent_unless_one_is_configured():
    fake = FakeOllama()

    chat(fake)

    assert "num_thread" not in fake.last_chat_body()["options"]


def test_a_configured_thread_count_is_sent_as_num_thread(monkeypatch):
    monkeypatch.setenv("LLM_NUM_THREAD", "6")
    fake = FakeOllama()

    chat(fake)

    assert fake.last_chat_body()["options"]["num_thread"] == 6


def test_history_is_sent_as_role_messages_after_the_system_prompt():
    fake = FakeOllama()
    history = [
        {"role": "user", "content": "Кучето ми се казва Рекс."},
        {"role": "assistant", "content": "Хубаво име!"},
        {"role": "user", "content": "Как се казва кучето ми?"},
    ]

    chat(fake, messages=history)

    sent = fake.last_chat_body()["messages"]
    assert sent[0]["role"] == "system"
    assert sent[1:] == history


def test_the_context_section_is_rendered_for_a_seeded_user():
    fake = FakeOllama()

    chat(fake, context=SEEDED_CONTEXT)

    prompt = system_prompt(fake)
    assert CONTEXT_HEADING in prompt
    assert "умерено" in prompt
    assert "„Разходка 20 минути“" in prompt
    assert "настроение средно 3.2 от 5" in prompt
    assert "желание за употреба средно 4.4 от 10" in prompt
    assert "дни с употреба: 1" in prompt
    assert "стрес, скука" in prompt
    assert "«стрес» се появява" in prompt
    assert "най-често тъга" in prompt
    assert "Дни подред без употреба: 3" in prompt
    assert "повишен риск" in prompt


def test_null_context_fields_are_omitted():
    fake = FakeOllama()

    chat(fake, context={"mode": "problem", "streakDays": 0})

    prompt = system_prompt(fake)
    assert "Дни подред без употреба: 0" in prompt
    for absent in ("Ниво на риск", "Задачи за днес", "Дневник", "Наблюдения", "Прогноза", "Тон"):
        assert absent not in prompt


def test_an_all_null_context_adds_no_section_at_all():
    fake = FakeOllama()

    chat(fake, context={"mode": None})

    assert CONTEXT_HEADING not in system_prompt(fake)


def test_the_summary_is_included_in_the_system_prompt():
    fake = FakeOllama()

    chat(fake, summary="Кучето на потребителя се казва Рекс.")

    prompt = system_prompt(fake)
    assert SUMMARY_HEADING in prompt
    assert "Рекс" in prompt


@pytest.mark.parametrize("mode", ["parent"])
def test_supporter_modes_never_get_person_at_risk_data_even_if_sent(mode):
    fake = FakeOllama()

    chat(fake, context={**SEEDED_CONTEXT, "mode": mode})

    prompt = system_prompt(fake)
    assert CONTEXT_HEADING not in prompt
    assert "Разходка" not in prompt
    # The seeded triggers and insight. Not the bare word "стрес": the scope
    # section names stress as a topic, which is not anyone's data.
    assert "скука" not in prompt
    assert "«стрес» се появява" not in prompt


def test_the_parent_persona_is_used_in_parent_mode():
    fake = FakeOllama()

    chat(fake, context={"mode": "parent"})

    assert "родител" in system_prompt(fake)


def test_the_crisis_rule_overrides_everything_for_a_crisis_risk_tag():
    fake = FakeOllama()

    chat(fake, emotionTag="crisis-risk")

    prompt = system_prompt(fake)
    assert CRISIS_SECTION in prompt
    assert "112" in prompt
    # Last, so nothing written after it can soften it.
    assert prompt.endswith(CRISIS_SECTION)


def test_a_parent_gets_the_parent_crisis_rule():
    fake = FakeOllama()

    chat(fake, emotionTag="crisis-risk", context={"mode": "parent"})

    assert system_prompt(fake).endswith(PARENT_CRISIS_SECTION)


@pytest.mark.parametrize("tag", ["neutral", "sad", "anxious", "hopeful"])
def test_no_crisis_rule_without_a_crisis_risk_tag(tag):
    fake = FakeOllama()

    chat(fake, emotionTag=tag)

    assert CRISIS_SECTION not in system_prompt(fake)


def test_the_scope_and_hard_limit_rules_are_always_in_the_prompt():
    fake = FakeOllama()

    chat(fake)

    prompt = system_prompt(fake)
    # The chat used to be told to answer everything; it now keeps to its scope
    # (tests/test_chat_scope.py has the detail).
    assert SCOPE_HEADING in prompt
    assert "Никога не казвай, че можеш да говориш само за зависимости" not in prompt
    assert "есе" in prompt
    assert "непълнолетен" in prompt
    assert "тест за наркотици" in prompt
    assert "самонараняване" in prompt
    assert "диагнози" in prompt
    assert "на английски" in prompt


def test_an_unreachable_ollama_is_a_503_before_any_line():
    response = chat(FakeOllama(unreachable=True))

    assert response.status_code == 503


def test_a_model_that_is_not_pulled_is_a_503():
    response = chat(FakeOllama(chat_status=404))

    assert response.status_code == 503


def test_an_error_mid_stream_ends_with_an_error_line():
    fake = FakeOllama(
        stream_lines=[
            {"message": {"role": "assistant", "content": "Добре"}, "done": False},
            {"error": "out of memory"},
        ]
    )

    lines = ndjson(chat(fake))

    assert lines[0] == {"delta": "Добре"}
    assert lines[-1] == {"error": "stream_failed"}


def test_a_stream_that_stops_without_done_ends_with_an_error_line():
    fake = FakeOllama(
        stream_lines=[{"message": {"role": "assistant", "content": "Добре"}, "done": False}]
    )

    assert ndjson(chat(fake))[-1] == {"error": "stream_ended"}


def test_old_history_is_trimmed_to_fit_num_ctx_keeping_the_system_prompt(monkeypatch):
    monkeypatch.setenv("LLM_NUM_CTX", "2048")
    fake = FakeOllama()
    history = []
    for turn in range(20):
        history.append({"role": "user", "content": f"Съобщение {turn} " + "дълго " * 60})
        history.append({"role": "assistant", "content": "Отговор " + "дълъг " * 60})
    history.append({"role": "user", "content": "Последното ми съобщение"})

    response = chat(fake, messages=history, summary="Рекс")

    assert response.status_code == 200
    sent = fake.last_chat_body()["messages"]
    assert sent[0]["role"] == "system"
    assert "Рекс" in sent[0]["content"]
    assert sent[1]["role"] == "user"
    assert sent[-1]["content"] == "Последното ми съобщение"
    assert len(sent) - 1 < len(history)


def test_messages_must_end_with_the_user():
    response = chat(FakeOllama(), messages=[{"role": "assistant", "content": "Здравей"}])

    assert response.status_code == 422


def test_an_unknown_emotion_tag_is_refused():
    assert chat(FakeOllama(), emotionTag="ecstatic").status_code == 422


def test_a_raw_risk_value_is_refused():
    response = chat(FakeOllama(), context={"riskLevel": "score 73"})

    assert response.status_code == 422


def test_chat_requires_the_api_key():
    app = FakeOllama().build_app()

    response = TestClient(app).post("/chat", json={"messages": []})

    assert response.status_code == 401


def test_no_message_or_context_text_is_logged(caplog):
    caplog.set_level(logging.DEBUG)
    secret = "Кучето ми се казва Рекс"

    chat(FakeOllama(), messages=[{"role": "user", "content": secret}], context=SEEDED_CONTEXT)
    chat(FakeOllama(unreachable=True), messages=[{"role": "user", "content": secret}])

    assert secret not in caplog.text
    assert "Разходка" not in caplog.text
