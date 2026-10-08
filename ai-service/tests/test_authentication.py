import pytest
from fastapi.testclient import TestClient

from app.main import app

# Every route but /health. The body is valid for each, so a 401 can only come
# from the key and a 200 proves the request got past it.
PROTECTED = [
    ("/classify-emotion", {"message": "Тъжно ми е"}),
    ("/predict-risk", {}),
    ("/predict-risk-ml", {}),
]

unauthenticated = TestClient(app)
KEY = app.state.settings.api_key


@pytest.mark.parametrize(("path", "body"), PROTECTED)
def test_a_request_without_a_key_is_refused(path, body):
    response = unauthenticated.post(path, json=body)

    assert response.status_code == 401
    assert response.json() == {"detail": "A valid X-Api-Key header is required."}


@pytest.mark.parametrize(("path", "body"), PROTECTED)
@pytest.mark.parametrize(
    "wrong_key",
    ["wrong-key", "", KEY + "x", KEY[:-1], KEY.upper(), "ключ-на-кирилица".encode()],
)
def test_a_request_with_a_wrong_key_is_refused(path, body, wrong_key):
    response = unauthenticated.post(path, json=body, headers={"X-Api-Key": wrong_key})

    assert response.status_code == 401


@pytest.mark.parametrize(("path", "body"), PROTECTED)
def test_a_request_with_the_right_key_gets_through(path, body):
    response = unauthenticated.post(path, json=body, headers={"X-Api-Key": KEY})

    assert response.status_code == 200


def test_the_key_is_checked_before_the_body():
    response = unauthenticated.post("/classify-emotion", json={"not": "a message"})

    assert response.status_code == 401


def test_health_needs_no_key():
    response = unauthenticated.get("/health")

    assert response.status_code == 200
    assert response.json() == {"status": "ok"}


def test_a_malformed_body_without_a_key_is_still_a_401():
    response = unauthenticated.post(
        "/classify-emotion", content=b"{not json", headers={"content-type": "application/json"}
    )

    assert response.status_code == 401


@pytest.mark.parametrize("path", ["/docs", "/redoc", "/openapi.json", "/no-such-route"])
def test_nothing_else_is_reachable_without_a_key(path):
    assert unauthenticated.get(path).status_code == 401


@pytest.mark.parametrize("path", ["/docs", "/redoc", "/openapi.json"])
def test_the_generated_docs_are_not_served_even_with_the_key(path):
    assert unauthenticated.get(path, headers={"X-Api-Key": KEY}).status_code == 404
