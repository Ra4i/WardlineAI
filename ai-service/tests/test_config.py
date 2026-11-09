import pytest

from app.config import Settings
from app.main import app


def test_tests_run_under_the_test_environment():
    assert app.state.settings.environment == "test"


def test_the_service_holds_no_database_credentials():
    assert app.state.settings.database_url is None


def test_startup_fails_when_a_database_url_is_supplied(monkeypatch):
    monkeypatch.setenv("DATABASE_URL", "postgresql://user:pass@localhost/wardlineai")

    with pytest.raises(RuntimeError, match="must never connect to a database"):
        Settings.from_env().validate()


@pytest.mark.parametrize("empty", ["", "   "])
def test_startup_fails_when_the_api_key_is_empty(monkeypatch, empty):
    monkeypatch.setenv("AI_SERVICE_API_KEY", empty)

    with pytest.raises(RuntimeError, match="AI_SERVICE_API_KEY"):
        Settings.from_env().validate()


def test_startup_fails_when_the_api_key_is_not_set_at_all(monkeypatch):
    monkeypatch.delenv("AI_SERVICE_API_KEY", raising=False)

    with pytest.raises(RuntimeError, match="openssl rand -hex 32"):
        Settings.from_env().validate()


def test_startup_fails_when_the_api_key_is_too_short(monkeypatch):
    monkeypatch.setenv("AI_SERVICE_API_KEY", "CHANGE_ME")

    with pytest.raises(RuntimeError, match="shorter than 16"):
        Settings.from_env().validate()


def test_a_long_enough_api_key_is_accepted(monkeypatch):
    monkeypatch.setenv("AI_SERVICE_API_KEY", "x" * 16)

    Settings.from_env().validate()


def test_the_app_cannot_be_built_without_an_api_key(monkeypatch):
    from app.main import create_app

    monkeypatch.setenv("AI_SERVICE_API_KEY", "")

    with pytest.raises(RuntimeError, match="AI_SERVICE_API_KEY"):
        create_app()


def test_the_thread_count_is_unset_by_default():
    assert Settings.from_env().llm_num_thread == 0


def test_startup_fails_on_a_negative_thread_count(monkeypatch):
    monkeypatch.setenv("LLM_NUM_THREAD", "-1")

    with pytest.raises(RuntimeError, match="LLM_NUM_THREAD"):
        Settings.from_env().validate()


@pytest.mark.parametrize("keep_alive", ["30m", "2h", "-1s", "1h30m", "500ms"])
def test_a_keep_alive_ollama_can_read_is_accepted(monkeypatch, keep_alive):
    monkeypatch.setenv("LLM_KEEP_ALIVE", keep_alive)

    Settings.from_env().validate()


# A bare "-1" looks like Ollama's own "never unload" sentinel and is accepted
# as the OLLAMA_KEEP_ALIVE environment variable, but as a per-request
# keep_alive it is parsed as a Go duration and refused -- which would make
# every chat request a 400 and every turn a reply-bank answer.
@pytest.mark.parametrize("keep_alive", ["-1", "0", "forever", "30 m", "m30"])
def test_startup_fails_on_a_keep_alive_ollama_cannot_read(monkeypatch, keep_alive):
    monkeypatch.setenv("LLM_KEEP_ALIVE", keep_alive)

    with pytest.raises(RuntimeError, match="LLM_KEEP_ALIVE"):
        Settings.from_env().validate()
