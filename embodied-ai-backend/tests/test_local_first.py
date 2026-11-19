import json
import re
import pytest
import threading
from app import create_app, detect_requested_scenario


def test_saved_cloud_key_does_not_select_cloud(monkeypatch):
    monkeypatch.setenv("GEMINI_API_KEY", "test-not-a-real-key")
    monkeypatch.delenv("LUMEN_CONVERSATION_PROVIDER", raising=False)
    config = create_app({"TESTING": True}).test_client().get("/conversation/config").get_json()
    assert config["provider"] == "local"
    assert config["cloud_answers"] is False


def test_hybrid_uses_local_text_and_gemini_voice(monkeypatch):
    monkeypatch.setenv("LUMEN_CONVERSATION_PROVIDER", "hybrid")
    config = create_app({"TESTING": True}).test_client().get("/conversation/config").get_json()
    assert config["provider"] == "hybrid"
    assert config["answer_engine"] == "ollama"
    assert config["voice_engine"] == "gemini-tts"
    assert config["recognition_engine"] == "faster-whisper"
    assert config["cloud_answers"] is False


def test_lobby_aliases_are_explicit_navigation():
    assert detect_requested_scenario("Take me to the main screen.") == "home"
    assert detect_requested_scenario("Could you take me back to the lobby?") == "home"
    assert detect_requested_scenario("Don't go to the lobby.") == ""
    assert detect_requested_scenario("What is in the lobby?") == ""
    assert detect_requested_scenario("Go to the museum near home.") == "museum"


def test_educational_answer_is_locally_generated_with_grounding(monkeypatch):
    calls = []
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            yield json.dumps({"message": {"content": "We see different portions of the Moon's sunlit half."}}).encode()
            yield b'{"done":true}'
    def post(url, **kwargs):
        assert url.endswith("/api/chat")
        calls.append(kwargs["json"])
        return Upstream()
    monkeypatch.setattr("app.requests.post", post)
    client = create_app({"TESTING": True}).test_client()
    response = client.post("/chat/stream", json={"query": "Why does the moon have phases?", "scenario": "classroom",
        "world_context": "Explicit shared preferences: visitor name=Robin; favourite topic=astronomy"})
    result = json.loads(response.data.splitlines()[-1])["result"]
    assert result["response_source"] == "ollama" and result["cloud_answer"] is False
    assert calls[0]["think"] is False
    assert "Robin" in calls[0]["messages"][0]["content"]
    assert result["next_scenario"] == ""


def test_actions_keep_deterministic_contract_without_waiting_for_llm(monkeypatch):
    def forbidden(*args, **kwargs): raise AssertionError("No inference needed for world travel")
    monkeypatch.setattr("app.requests.post", forbidden)
    response = create_app({"TESTING": True}).test_client().post("/chat/stream", json={"query": "take me to the museum", "scenario": "classroom"})
    result = json.loads(response.data)["result"]
    assert result["next_scenario"] == "museum"


def test_explicit_preference_recall_does_not_invent_guide_identity(monkeypatch):
    def forbidden(*args, **kwargs): raise AssertionError("Recall should read state")
    monkeypatch.setattr("app.requests.post", forbidden)
    response = create_app({"TESTING": True}).test_client().post("/chat/stream", json={
        "query": "What is my name and favourite topic?", "scenario": "general_assistant",
        "world_context": "Explicit shared preferences: visitor name=Robin; favourite topic=astronomy. This speaker's last four exchanges: none"})
    result = json.loads(response.data)["result"]
    assert result["response"] == "Your name is Robin. Your favourite topic is astronomy."
    assert result["response_source"] == "local-memory"


def test_grounded_hallucination_never_reaches_captions_or_speech(monkeypatch):
    wrong = "The Moon changes phases because Earth casts a shadow on it."

    class Upstream:
        def __enter__(self):
            return self

        def __exit__(self, *args):
            pass

        def raise_for_status(self):
            pass

        def iter_lines(self, chunk_size):
            yield json.dumps({"message": {"content": wrong}}).encode()
            yield b'{"done":true}'

    monkeypatch.setattr("app.requests.post", lambda *args, **kwargs: Upstream())
    client = create_app({"TESTING": True}).test_client()
    response = client.post("/chat/stream", json={
        "query": "What makes the moon look different throughout the month?",
        "scenario": "classroom",
    })
    packets = [json.loads(line) for line in response.data.splitlines()]
    assert [packet["event"] for packet in packets] == ["delta", "sentence", "done"]
    assert all(wrong not in json.dumps(packet) for packet in packets)
    result = packets[-1]["result"]
    assert result["response_source"] == "local-reference"
    assert "illuminated half" in result["response"]


def test_twenty_minute_study_plan_respects_total(monkeypatch):
    def forbidden(*args, **kwargs):
        raise AssertionError("The exact time allocation should be computed locally")

    monkeypatch.setattr("app.requests.post", forbidden)
    client = create_app({"TESTING": True}).test_client()
    result = json.loads(client.post("/chat/stream", json={
        "query": "Suggest a twenty-minute study routine with a short break.",
        "scenario": "general_assistant",
    }).data)["result"]
    assert result["response_source"] == "local-plan"
    assert [int(number) for number in re.findall(r"\d+", result["response"])] == [14, 3, 3]


@pytest.mark.parametrize("scenario,query,expected", [
    ("classroom", "Does Earth's shadow cause the phases of the Moon?", "illuminated half"),
    ("classroom", "How does gravity keep the planets in orbit?", "sideways motion"),
    ("classroom", "What is the difference between mass and weight?", "newtons"),
    ("classroom", "Compare plant cells and animal cells.", "chloroplasts"),
    ("classroom", "Explain the Pythagorean theorem using a 3-4-5 triangle.", "25"),
    ("ancient_rome", "When did the Colosseum open?", "AD 80"),
    ("ancient_rome", "Are these fighters real people from ancient Rome?", "fictional digital characters"),
    ("cafe", "I do not drink coffee. What else can I order?", "Karak chai"),
    ("classroom", "Who was the first person ever to count the stars?", "No reliable surviving record"),
    ("ancient_rome", "How did Roman citizens buy food?", "coins"),
    ("museum", "What should I notice in a painting?", "light and color"),
])
def test_detailed_questions_use_grounding_without_replacing_exhibits(monkeypatch, scenario, query, expected):
    wrong = "This is a deliberately incorrect claim."
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            yield json.dumps({"message": {"content": wrong}}).encode()
            yield b'{"done":true}'
    calls = []
    def post(url, **kwargs):
        calls.append(url)
        return Upstream()
    monkeypatch.setattr("app.requests.post", post)
    packets = [json.loads(line) for line in create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": query, "scenario": scenario}).data.splitlines()]
    result = packets[-1]["result"]
    assert calls and all(url.endswith("/api/chat") for url in calls)
    assert result["response_source"] == "local-reference"
    assert expected in result["response"]
    assert result.get("next_scenario", "") == ""
    assert result["action"] != "show_model"
    assert all(wrong not in json.dumps(packet) for packet in packets)


def test_unavailable_model_has_no_false_display_action(monkeypatch):
    def forbidden(*args, **kwargs): raise AssertionError("Unknown models need no inference")
    monkeypatch.setattr("app.requests.post", forbidden)
    result = json.loads(create_app({"TESTING": True}).test_client().post("/chat/stream", json={
        "query": "Show me an Eiffel Tower model", "scenario": "classroom"}).data)["result"]
    assert "not in this collection" in result["response"]
    assert result["action"] == "explain"
    assert not result.get("navigation_target")


def test_practice_request_explains_the_actual_controls(monkeypatch):
    def forbidden(*args, **kwargs): raise AssertionError("Practice controls are authored locally")
    monkeypatch.setattr("app.requests.post", forbidden)
    result = json.loads(create_app({"TESTING": True}).test_client().post("/chat/stream", json={
        "query": "Help me practice an interview.", "scenario": "cafe"}).data)["result"]
    assert "Optional practice" in result["response"] and "Interview" in result["response"]
    assert "cannot" not in result["response"]
    assert result["response_source"] == "local-guidance"


def test_exhibit_question_in_another_world_omits_unrelated_closing_comment(monkeypatch):
    fact = "An atom has a nucleus surrounded by electrons."
    unrelated = "I cannot share personal memories of this cafe."
    drained = []
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            for sentence in (fact, " " + unrelated):
                yield json.dumps({"message": {"content": sentence}}).encode()
            drained.append(True)
            yield b'{"done":true}'
    monkeypatch.setattr("app.requests.post", lambda *args, **kwargs: Upstream())
    packets = [json.loads(line) for line in create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": "Stay here and explain what an atom is.", "scenario": "cafe"}).data.splitlines()]
    assert packets[-1]["result"]["response"] == fact
    assert not packets[-1]["result"].get("next_scenario")
    assert all(unrelated not in json.dumps(packet) for packet in packets)
    assert drained == [True], "Finish the model stream so Ollama releases its inference slot"


@pytest.mark.parametrize("topic,claim", [
    ("cell_comparison", "Plant cells have cell walls and chloroplasts while lacking the nucleus found in animal cells."),
    ("cell_comparison", "Plant cells differ from animal cells because they possess cell walls, chloroplasts, and large central vacuoles while lacking the latter features."),
    ("pythagoras_example", "The 3-4-5 triangle works because $3^2 + 4^2 = 25 = 5^2$."),
    ("antikythera_function", "The Antikythera calculator may predict the Sun and Moon but its function is not definitively known."),
])
def test_misleading_qualifiers_and_unspoken_math_are_rejected(topic, claim):
    from app import supports_guide_reference
    assert not supports_guide_reference(topic, claim)


def test_cancelled_client_does_not_abort_the_model_worker(monkeypatch):
    from app import local_model_packets
    release = threading.Event()
    drained = threading.Event()
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            yield b'{"message":{"content":"Hello"}}'
            assert release.wait(2)
            yield b'{"message":{"content":" there."}}'
            drained.set()
            yield b'{"done":true}'
    monkeypatch.setattr("app.requests.post", lambda *args, **kwargs: Upstream())
    stream = local_model_packets("http://127.0.0.1/api/chat", {})
    assert next(stream)["message"]["content"] == "Hello"
    stream.close()
    release.set()
    assert drained.wait(2), "Interrupted clients must leave the model able to serve the next turn"
