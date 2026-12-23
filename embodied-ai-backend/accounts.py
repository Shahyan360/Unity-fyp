"""Local Lumen accounts: sign up, sign in, sessions and exploration progress.

Accounts stay on this computer in one SQLite file. Passwords are stored only as
salted scrypt hashes and session tokens only as SHA-256 digests, so a copied
database cannot be used to sign in. Nothing here contacts a remote service.
"""
from __future__ import annotations

import base64
import hashlib
import hmac
import json
import os
import re
import secrets
import sqlite3
import threading
import time
import uuid
from pathlib import Path
from typing import Any

from flask import Flask, g, jsonify, request

SESSION_DAYS = 30
SCRYPT_N, SCRYPT_R, SCRYPT_P = 2 ** 14, 8, 1
EMAIL = re.compile(r"^[^@\s]{1,64}@[^@\s]{1,189}\.[^@\s]{2,63}$")
WORLDS = ("general_assistant", "cafe", "classroom", "ancient_rome", "museum")
EVENTS = ("visit", "conversation", "discovery")
MAX_FAILURES, FAILURE_WINDOW = 8, 600


def default_data_dir() -> Path:
    configured = os.getenv("LUMEN_DATA_DIR", "").strip()
    if configured:
        return Path(configured)
    base = os.getenv("LOCALAPPDATA") or str(Path.home() / ".local" / "share")
    return Path(base) / "Lumen"


def hash_password(password: str, salt: bytes | None = None) -> str:
    salt = salt or secrets.token_bytes(16)
    digest = hashlib.scrypt(password.encode("utf-8"), salt=salt, n=SCRYPT_N, r=SCRYPT_R, p=SCRYPT_P, dklen=32)
    encode = lambda raw: base64.urlsafe_b64encode(raw).decode("ascii").rstrip("=")
    return f"scrypt${SCRYPT_N}${SCRYPT_R}${SCRYPT_P}${encode(salt)}${encode(digest)}"


def verify_password(password: str, stored: str) -> bool:
    try:
        scheme, n, r, p, salt, expected = stored.split("$")
        if scheme != "scrypt":
            return False
        decode = lambda text: base64.urlsafe_b64decode(text + "=" * (-len(text) % 4))
        digest = hashlib.scrypt(password.encode("utf-8"), salt=decode(salt), n=int(n), r=int(r), p=int(p), dklen=32)
        return hmac.compare_digest(digest, decode(expected))
    except (ValueError, TypeError):
        return False


# Spend the same work on unknown emails so response timing does not reveal accounts.
_DUMMY_HASH = hash_password("lumen-timing-equaliser", b"\0" * 16)


def password_problem(password: Any) -> str:
    if not isinstance(password, str) or len(password) < 8:
        return "Use a password with at least 8 characters."
    if len(password) > 128:
        return "Use a password shorter than 128 characters."
    if password.isdigit() or password.isalpha() or len(set(password)) < 4:
        return "Mix letters with numbers or symbols to make your password harder to guess."
    return ""


class AccountStore:
    def __init__(self, path: Path):
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self.lock = threading.Lock()
        self.failures: dict[str, list[float]] = {}
        with self.connect() as db:
            db.executescript("""
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS users (
                    id TEXT PRIMARY KEY, email TEXT NOT NULL UNIQUE COLLATE NOCASE, name TEXT NOT NULL,
                    password_hash TEXT NOT NULL, created_at REAL NOT NULL, last_login REAL,
                    preferences TEXT NOT NULL DEFAULT '{}');
                CREATE TABLE IF NOT EXISTS tokens (
                    token_hash TEXT PRIMARY KEY, user_id TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                    created_at REAL NOT NULL, expires_at REAL NOT NULL, client TEXT NOT NULL DEFAULT '');
                CREATE TABLE IF NOT EXISTS events (
                    id INTEGER PRIMARY KEY AUTOINCREMENT, user_id TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                    kind TEXT NOT NULL, world TEXT NOT NULL, item TEXT NOT NULL DEFAULT '', created_at REAL NOT NULL);
                CREATE INDEX IF NOT EXISTS events_user ON events(user_id, kind);
            """)

    def connect(self) -> sqlite3.Connection:
        db = sqlite3.connect(self.path, timeout=10)
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA foreign_keys=ON")
        return db

    # -- rate limiting -------------------------------------------------
    def limited(self, key: str) -> bool:
        now = time.time()
        with self.lock:
            recent = [t for t in self.failures.get(key, []) if now - t < FAILURE_WINDOW]
            self.failures[key] = recent
            return len(recent) >= MAX_FAILURES

    def fail(self, key: str) -> None:
        with self.lock:
            self.failures.setdefault(key, []).append(time.time())

    def clear_failures(self, key: str) -> None:
        with self.lock:
            self.failures.pop(key, None)

    # -- users and tokens -----------------------------------------------
    @staticmethod
    def public(row: sqlite3.Row) -> dict[str, Any]:
        return {"id": row["id"], "email": row["email"], "name": row["name"], "created_at": row["created_at"],
                "preferences": json.loads(row["preferences"] or "{}")}

    def create_user(self, name: str, email: str, password: str) -> dict[str, Any] | None:
        user_id = uuid.uuid4().hex
        try:
            with self.connect() as db:
                db.execute("INSERT INTO users (id,email,name,password_hash,created_at) VALUES (?,?,?,?,?)",
                           (user_id, email, name, hash_password(password), time.time()))
                return self.public(db.execute("SELECT * FROM users WHERE id=?", (user_id,)).fetchone())
        except sqlite3.IntegrityError:
            return None

    def authenticate(self, email: str, password: str) -> dict[str, Any] | None:
        with self.connect() as db:
            row = db.execute("SELECT * FROM users WHERE email=?", (email,)).fetchone()
            if row is None:
                verify_password(password, _DUMMY_HASH)
                return None
            if not verify_password(password, row["password_hash"]):
                return None
            db.execute("UPDATE users SET last_login=? WHERE id=?", (time.time(), row["id"]))
            return self.public(row)

    def issue_token(self, user_id: str, client: str) -> str:
        token = secrets.token_urlsafe(32)
        now = time.time()
        with self.connect() as db:
            db.execute("DELETE FROM tokens WHERE expires_at<?", (now,))
            db.execute("INSERT INTO tokens VALUES (?,?,?,?,?)",
                       (self.digest(token), user_id, now, now + SESSION_DAYS * 86400, client[:40]))
        return token

    @staticmethod
    def digest(token: str) -> str:
        return hashlib.sha256(token.encode("utf-8")).hexdigest()

    def user_for_token(self, token: str) -> dict[str, Any] | None:
        if not token or len(token) > 200:
            return None
        with self.connect() as db:
            row = db.execute("""SELECT users.* FROM tokens JOIN users ON users.id=tokens.user_id
                                WHERE tokens.token_hash=? AND tokens.expires_at>?""",
                             (self.digest(token), time.time())).fetchone()
            return self.public(row) if row else None

    def revoke(self, token: str) -> None:
        with self.connect() as db:
            db.execute("DELETE FROM tokens WHERE token_hash=?", (self.digest(token),))

    def update_profile(self, user_id: str, name: str | None, preferences: dict | None) -> dict[str, Any]:
        with self.connect() as db:
            if name is not None:
                db.execute("UPDATE users SET name=? WHERE id=?", (name, user_id))
            if preferences is not None:
                current = json.loads(db.execute("SELECT preferences FROM users WHERE id=?", (user_id,)).fetchone()[0] or "{}")
                current.update(preferences)
                db.execute("UPDATE users SET preferences=? WHERE id=?", (json.dumps(current)[:4000], user_id))
            return self.public(db.execute("SELECT * FROM users WHERE id=?", (user_id,)).fetchone())

    def change_password(self, user_id: str, current: str, new: str, keep_token: str) -> bool:
        with self.connect() as db:
            row = db.execute("SELECT password_hash FROM users WHERE id=?", (user_id,)).fetchone()
            if row is None or not verify_password(current, row[0]):
                return False
            db.execute("UPDATE users SET password_hash=? WHERE id=?", (hash_password(new), user_id))
            # Sign out every other device after a password change.
            db.execute("DELETE FROM tokens WHERE user_id=? AND token_hash<>?", (user_id, self.digest(keep_token)))
            return True

    def delete_user(self, user_id: str, password: str) -> bool:
        with self.connect() as db:
            row = db.execute("SELECT password_hash FROM users WHERE id=?", (user_id,)).fetchone()
            if row is None or not verify_password(password, row[0]):
                return False
            db.execute("DELETE FROM users WHERE id=?", (user_id,))
            return True

    # -- progress -------------------------------------------------------
    def record(self, user_id: str, kind: str, world: str, item: str) -> None:
        with self.connect() as db:
            if kind == "discovery" and db.execute(
                    "SELECT 1 FROM events WHERE user_id=? AND kind=? AND world=? AND item=?",
                    (user_id, kind, world, item)).fetchone():
                return
            db.execute("INSERT INTO events (user_id,kind,world,item,created_at) VALUES (?,?,?,?,?)",
                       (user_id, kind, world, item, time.time()))

    def progress(self, user_id: str) -> dict[str, Any]:
        with self.connect() as db:
            rows = db.execute("SELECT kind,world,item,created_at FROM events WHERE user_id=? ORDER BY created_at",
                              (user_id,)).fetchall()
        visited = sorted({r["world"] for r in rows if r["kind"] == "visit"})
        conversations = {w: 0 for w in WORLDS}
        for r in rows:
            if r["kind"] == "conversation":
                conversations[r["world"]] += 1
        discoveries = [{"world": r["world"], "item": r["item"], "at": r["created_at"]} for r in rows if r["kind"] == "discovery"]
        days = sorted({time.strftime("%Y-%m-%d", time.localtime(r["created_at"])) for r in rows}, reverse=True)
        streak, cursor = 0, time.time()
        for day in days:
            if day == time.strftime("%Y-%m-%d", time.localtime(cursor)):
                streak += 1
                cursor -= 86400
            else:
                break
        last = rows[-1]["world"] if rows else ""
        explorable = [w for w in WORLDS if w != "general_assistant"]
        return {"worlds_visited": visited, "conversations": conversations,
                "total_conversations": sum(conversations.values()), "discoveries": discoveries[-200:],
                "discovery_count": len(discoveries), "streak_days": streak, "last_world": last,
                "completion": round(len([w for w in explorable if w in visited]) / len(explorable), 2)}


def bearer() -> str:
    header = request.headers.get("Authorization", "")
    return header[7:].strip() if header.lower().startswith("bearer ") else ""


def register_accounts(app: Flask) -> AccountStore:
    path = app.config.get("ACCOUNTS_DB")
    if not path:
        if app.config.get("TESTING"):
            import tempfile
            path = Path(tempfile.mkdtemp(prefix="lumen-accounts-")) / "accounts.sqlite3"
        else:
            path = default_data_dir() / "accounts.sqlite3"
    store = AccountStore(Path(path))
    app.extensions["lumen_accounts"] = store

    def body() -> dict[str, Any]:
        payload = request.get_json(silent=True)
        return payload if isinstance(payload, dict) else {}

    def client_key(email: str) -> str:
        return f"{request.remote_addr}|{email}"

    def signed_in():
        user = store.user_for_token(bearer())
        if user is None:
            return None, (jsonify(error="Please sign in again."), 401)
        g.lumen_user = user
        return user, None

    def clean_name(value: Any) -> str:
        return re.sub(r"\s+", " ", value).strip()[:60] if isinstance(value, str) else ""

    @app.post("/auth/signup")
    def signup():
        payload = body()
        name = clean_name(payload.get("name"))
        email = str(payload.get("email", "")).strip().lower()
        password = payload.get("password")
        if not name:
            return jsonify(error="Tell us what to call you."), 400
        if len(email) > 254 or not EMAIL.match(email):
            return jsonify(error="Enter a valid email address."), 400
        problem = password_problem(password)
        if problem:
            return jsonify(error=problem), 400
        if store.limited(client_key("signup")):
            return jsonify(error="Too many attempts. Please wait a few minutes."), 429
        user = store.create_user(name, email, password)
        if user is None:
            store.fail(client_key("signup"))
            return jsonify(error="An account with this email already exists. Sign in instead."), 409
        token = store.issue_token(user["id"], str(payload.get("client", "")))
        return jsonify(token=token, user=user, progress=store.progress(user["id"])), 201

    @app.post("/auth/login")
    def login():
        payload = body()
        email = str(payload.get("email", "")).strip().lower()
        password = payload.get("password")
        if not email or not isinstance(password, str) or not password:
            return jsonify(error="Enter your email and password."), 400
        key = client_key(email)
        if store.limited(key):
            return jsonify(error="Too many attempts. Please wait a few minutes and try again."), 429
        user = store.authenticate(email, password[:256])
        if user is None:
            store.fail(key)
            return jsonify(error="That email and password don't match an account."), 401
        store.clear_failures(key)
        token = store.issue_token(user["id"], str(payload.get("client", "")))
        return jsonify(token=token, user=user, progress=store.progress(user["id"]))

    @app.post("/auth/logout")
    def logout():
        token = bearer()
        if token:
            store.revoke(token)
        return jsonify(signed_out=True)

    @app.get("/auth/me")
    def me():
        user, error = signed_in()
        if error:
            return error
        return jsonify(user=user, progress=store.progress(user["id"]))

    @app.patch("/auth/me")
    def update_me():
        user, error = signed_in()
        if error:
            return error
        payload = body()
        name = clean_name(payload["name"]) if "name" in payload else None
        if name is not None and not name:
            return jsonify(error="Your name can't be empty."), 400
        preferences = payload.get("preferences")
        if preferences is not None and not isinstance(preferences, dict):
            return jsonify(error="Preferences must be an object."), 400
        return jsonify(user=store.update_profile(user["id"], name, preferences))

    @app.post("/auth/password")
    def change_password():
        user, error = signed_in()
        if error:
            return error
        payload = body()
        problem = password_problem(payload.get("new_password"))
        if problem:
            return jsonify(error=problem), 400
        if store.limited(client_key(user["email"])):
            return jsonify(error="Too many attempts. Please wait a few minutes."), 429
        if not store.change_password(user["id"], str(payload.get("current_password", "")), payload["new_password"], bearer()):
            store.fail(client_key(user["email"]))
            return jsonify(error="Your current password is not correct."), 403
        return jsonify(changed=True)

    @app.delete("/auth/me")
    def delete_me():
        user, error = signed_in()
        if error:
            return error
        if not store.delete_user(user["id"], str(body().get("password", ""))):
            return jsonify(error="Your password is not correct."), 403
        return jsonify(deleted=True)

    @app.get("/progress")
    def progress():
        user, error = signed_in()
        if error:
            return error
        return jsonify(store.progress(user["id"]))

    @app.post("/progress/event")
    def progress_event():
        user, error = signed_in()
        if error:
            return error
        payload = body()
        kind, world = str(payload.get("type", "")), str(payload.get("world", ""))
        item = re.sub(r"\s+", " ", str(payload.get("item", ""))).strip()[:80]
        if kind not in EVENTS or world not in WORLDS:
            return jsonify(error="Unknown progress event."), 400
        if kind == "discovery" and not item:
            return jsonify(error="A discovery needs an item name."), 400
        store.record(user["id"], kind, world, item)
        return jsonify(store.progress(user["id"]))

    return store
