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
