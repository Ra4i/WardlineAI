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
