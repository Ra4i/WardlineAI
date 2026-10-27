"""Startup: check Ollama and the model, warm the model up, never crash."""

import logging

import pytest
from fastapi.testclient import TestClient

from tests.fake_ollama import FakeOllama


@pytest.fixture(autouse=True)
def _startup_check_on(monkeypatch):
    monkeypatch.setenv("LLM_STARTUP_CHECK", "true")
    monkeypatch.setenv("LLM_STARTUP_ATTEMPTS", "2")
    monkeypatch.setenv("LLM_STARTUP_RETRY_SECONDS", "0")


def start(fake: FakeOllama) -> None:
    # Entering the client runs the lifespan; leaving it waits for nothing, so
    # the background check gets a moment to finish first.
    with TestClient(fake.build_app()) as client:
        assert client.get("/health").status_code == 200
        client.portal.call(_settle)


async def _settle() -> None:
    import asyncio

    for _ in range(50):
        await asyncio.sleep(0)


def test_a_pulled_model_is_warmed_up_with_the_chat_options_and_system_prompt():
    fake = FakeOllama()

    start(fake)

    bodies = fake.chat_bodies()
    assert len(bodies) == 1
    warm_up = bodies[0]
    assert warm_up["options"]["num_ctx"] == 8192
    assert warm_up["options"]["temperature"] == 0.4
    assert warm_up["keep_alive"] == "30m"
    assert warm_up["messages"][0]["role"] == "system"
    assert "WardlineAI" in warm_up["messages"][0]["content"]


def test_a_missing_model_logs_the_pull_command_and_does_not_crash(caplog):
    caplog.set_level(logging.WARNING)
    fake = FakeOllama(model_pulled=False)

    start(fake)

    assert "docker compose exec ollama ollama pull" in caplog.text
    assert fake.chat_bodies() == []


def test_an_unreachable_ollama_logs_a_warning_and_does_not_crash(caplog):
    caplog.set_level(logging.WARNING)

    start(FakeOllama(unreachable=True))

    assert "not reachable" in caplog.text


def test_no_startup_check_when_it_is_switched_off(monkeypatch):
    monkeypatch.setenv("LLM_STARTUP_CHECK", "false")
    fake = FakeOllama()

    start(fake)

    assert fake.requests == []
