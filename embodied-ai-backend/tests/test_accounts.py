import pytest

from app import create_app
from accounts import hash_password, verify_password


@pytest.fixture()
def client(tmp_path):
    app = create_app({"TESTING": True, "ACCOUNTS_DB": str(tmp_path / "accounts.sqlite3")})
    return app.test_client()


def signup(client, email="ada@example.com", password="curious-42", name="Ada"):
    return client.post("/auth/signup", json={"name": name, "email": email, "password": password, "client": "test"})


def auth(token):
    return {"Authorization": f"Bearer {token}"}


def test_password_hash_is_salted_and_verifies():
    first, second = hash_password("curious-42"), hash_password("curious-42")
    assert first != second and first.startswith("scrypt$")
    assert verify_password("curious-42", first)
    assert not verify_password("curious-43", first)
    assert not verify_password("x", "not-a-hash")


def test_signup_login_me_logout_round_trip(client):
    created = signup(client)
    assert created.status_code == 201
    body = created.get_json()
    assert body["user"]["email"] == "ada@example.com" and body["user"]["name"] == "Ada"
    assert "password" not in str(body["user"]).lower()
    me = client.get("/auth/me", headers=auth(body["token"]))
    assert me.status_code == 200 and me.get_json()["user"]["name"] == "Ada"

    login = client.post("/auth/login", json={"email": "ADA@example.com ", "password": "curious-42"})
    assert login.status_code == 200
    token = login.get_json()["token"]
    assert token != body["token"]

    assert client.post("/auth/logout", headers=auth(token)).get_json() == {"signed_out": True}
    assert client.get("/auth/me", headers=auth(token)).status_code == 401
    # Signing out one device does not sign out the other.
    assert client.get("/auth/me", headers=auth(body["token"])).status_code == 200


@pytest.mark.parametrize("payload,message", [
    ({"name": "", "email": "a@b.co", "password": "curious-42"}, "call you"),
    ({"name": "A", "email": "not-an-email", "password": "curious-42"}, "valid email"),
    ({"name": "A", "email": "a@b.co", "password": "short1"}, "at least 8"),
    ({"name": "A", "email": "a@b.co", "password": "12345678"}, "Mix letters"),
])
def test_signup_validation(client, payload, message):
    response = client.post("/auth/signup", json=payload)
    assert response.status_code == 400 and message in response.get_json()["error"]


def test_duplicate_email_is_rejected_case_insensitively(client):
    assert signup(client).status_code == 201
    duplicate = signup(client, email="Ada@Example.com")
    assert duplicate.status_code == 409 and "already exists" in duplicate.get_json()["error"]


def test_wrong_password_and_unknown_email_share_one_message(client):
    signup(client)
    wrong = client.post("/auth/login", json={"email": "ada@example.com", "password": "nope-nope-1"})
    unknown = client.post("/auth/login", json={"email": "who@example.com", "password": "nope-nope-1"})
    assert wrong.status_code == unknown.status_code == 401
    assert wrong.get_json() == unknown.get_json()


def test_repeated_failures_are_rate_limited(client):
    signup(client)
    for _ in range(8):
        client.post("/auth/login", json={"email": "ada@example.com", "password": "wrong-pass-1"})
    blocked = client.post("/auth/login", json={"email": "ada@example.com", "password": "curious-42"})
    assert blocked.status_code == 429


def test_profile_update_and_password_change_signs_out_other_devices(client):
    first = signup(client).get_json()["token"]
    second = client.post("/auth/login", json={"email": "ada@example.com", "password": "curious-42"}).get_json()["token"]
    updated = client.patch("/auth/me", headers=auth(first), json={"name": "  Ada   Lovelace ", "preferences": {"voice": "on"}})
    assert updated.get_json()["user"]["name"] == "Ada Lovelace"
    assert updated.get_json()["user"]["preferences"] == {"voice": "on"}
    bad = client.post("/auth/password", headers=auth(first), json={"current_password": "wrong-one-1", "new_password": "brand-new-9"})
    assert bad.status_code == 403
    ok = client.post("/auth/password", headers=auth(first), json={"current_password": "curious-42", "new_password": "brand-new-9"})
    assert ok.status_code == 200
    assert client.get("/auth/me", headers=auth(first)).status_code == 200
    assert client.get("/auth/me", headers=auth(second)).status_code == 401
    assert client.post("/auth/login", json={"email": "ada@example.com", "password": "brand-new-9"}).status_code == 200


def test_progress_events_summarise_visits_conversations_and_unique_discoveries(client):
    token = signup(client).get_json()["token"]
    for event in [{"type": "visit", "world": "ancient_rome"}, {"type": "visit", "world": "museum"},
                  {"type": "conversation", "world": "ancient_rome"}, {"type": "conversation", "world": "ancient_rome"},
                  {"type": "discovery", "world": "museum", "item": "Rosetta Stone"},
                  {"type": "discovery", "world": "museum", "item": "Rosetta Stone"}]:
        assert client.post("/progress/event", headers=auth(token), json=event).status_code == 200
    progress = client.get("/progress", headers=auth(token)).get_json()
    assert progress["worlds_visited"] == ["ancient_rome", "museum"]
    assert progress["conversations"]["ancient_rome"] == 2 and progress["total_conversations"] == 2
    assert progress["discovery_count"] == 1 and progress["completion"] == 0.5
    assert progress["streak_days"] == 1 and progress["last_world"] == "museum"
    assert client.post("/progress/event", headers=auth(token), json={"type": "hack", "world": "museum"}).status_code == 400
    assert client.get("/progress").status_code == 401


def test_account_deletion_requires_password(client):
    token = signup(client).get_json()["token"]
    assert client.delete("/auth/me", headers=auth(token), json={"password": "wrong-pass-1"}).status_code == 403
    assert client.delete("/auth/me", headers=auth(token), json={"password": "curious-42"}).get_json() == {"deleted": True}
    assert client.post("/auth/login", json={"email": "ada@example.com", "password": "curious-42"}).status_code == 401


def test_hosted_web_origin_may_reach_the_local_runtime_but_others_may_not(client):
    allowed = client.options("/auth/me", headers={"Origin": "https://lumen-embodied-ai.vercel.app",
                                                  "Access-Control-Request-Method": "GET",
                                                  "Access-Control-Request-Private-Network": "true"})
    assert allowed.status_code == 200
    assert allowed.headers.get("Access-Control-Allow-Private-Network") == "true"
    assert allowed.headers.get("Access-Control-Allow-Origin") == "https://lumen-embodied-ai.vercel.app"
    current = client.options("/auth/me", headers={"Origin": "https://odyvia.vercel.app",
                                                  "Access-Control-Request-Method": "GET",
                                                  "Access-Control-Request-Private-Network": "true"})
    assert current.status_code == 200
    assert current.headers.get("Access-Control-Allow-Origin") == "https://odyvia.vercel.app"
    blocked = client.get("/health", headers={"Origin": "https://evil.example"})
    assert blocked.status_code == 403
    lookalike = client.get("/health", headers={"Origin": "https://odyvia.vercel.app.evil.example"})
    assert lookalike.status_code == 403
