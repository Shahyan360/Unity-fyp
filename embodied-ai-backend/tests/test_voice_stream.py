import json
from app import create_app


def test_streamed_curated_reply_keeps_contract_and_character():
    app = create_app({"TESTING": True})
    response = app.test_client().post("/chat/stream", json={"query": "who are you", "scenario": "museum", "speaker_id": "orion"})
    packets = [json.loads(line) for line in response.data.splitlines()]
    assert packets[-1]["event"] == "done"
    result = packets[-1]["result"]
    assert result["speaker_name"] == "Omar" and "Omar" in result["response"]
    assert result["next_scenario"] == ""


def test_tokens_and_sentence_arrive_before_final_response(monkeypatch):
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            for text in ["A blue feather", " can tell a story.", " What caught your eye?"]:
                yield json.dumps({"message": {"content": text}}).encode()
            yield b'{"done":true}'
    calls = []
    def generate(url, **kwargs):
        calls.append(kwargs["json"])
        return Upstream()
    monkeypatch.setattr("app.requests.post", generate)
    client = create_app({"TESTING": True}).test_client()
    response = client.post("/chat/stream", json={"query": "A blue feather caught my eye today", "scenario": "museum", "speaker_id": "orion"}, buffered=False)
    iterator = iter(response.response)
    assert json.loads(next(iterator))["event"] == "delta"
    remaining = [json.loads(p) for p in iterator]
    assert any(p["event"] == "sentence" for p in remaining)
    result = remaining[-1]["result"]
    assert result["response_source"] == "ollama" and result["speaker_id"] == "orion"
    assert calls[0]["stream"] is True and "format" not in calls[0]
    history = client.get("/sessions/"+result["session_id"]+"/history").get_json()["history"]
    assert len(history) == 2


def test_stream_unavailable_model_gives_honest_offline_reply_not_an_invented_answer(monkeypatch):
    import requests
    def broken(*args, **kwargs): raise requests.ConnectionError("offline")
    monkeypatch.setattr("app.requests.post", broken)
    response = create_app({"TESTING": True}).test_client().post("/chat/stream", json={"query": "A blue feather caught my eye today", "scenario": "museum"})
    packets = [json.loads(line) for line in response.data.splitlines()]
    assert [p["event"] for p in packets] == ["done"]
    result = packets[0]["result"]
    assert result["response_source"] == "fallback" and result["offline"] is True
    assert "couldn’t get a usable answer from the local model" in result["response"]
    assert "offline" in result["diagnostic"]
    assert result["next_scenario"] == ""


def test_stream_failure_after_partial_answer_stays_explicit(monkeypatch):
    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            yield json.dumps({"message": {"content": "A blue feather"}}).encode()
            import requests
            raise requests.exceptions.ChunkedEncodingError("connection dropped")
    monkeypatch.setattr("app.requests.post", lambda url, **kwargs: Upstream())
    response = create_app({"TESTING": True}).test_client().post("/chat/stream", json={"query": "A blue feather caught my eye today", "scenario": "museum"})
    packets = [json.loads(line) for line in response.data.splitlines()]
    assert packets[0] == {"event": "delta", "text": "A blue feather"}
    # The partial answer is never followed by a second, contradictory fallback answer.
    assert packets[-1]["event"] == "error" and "did not finish" in packets[-1]["text"]
    assert not any(p["event"] == "done" for p in packets)


def test_transcribe_rejects_invalid_and_oversized_audio():
    client = create_app({"TESTING": True}).test_client()
    assert client.post("/transcribe", data=b"not a wav").status_code == 400
    assert client.post("/transcribe", data=b"x"*600001).status_code == 413
    assert client.get("/voice/health").get_json()["engine"] == "faster-whisper"


def test_appearance_personality_does_not_override_scenario():
    client = create_app({"TESTING": True}).test_client()
    a = client.post("/chat/stream", json={"query": "who are you", "scenario": "ancient_rome", "speaker_id": "kai"})
    b = client.post("/chat/stream", json={"query": "who are you", "scenario": "classroom", "speaker_id": "theo"})
    first, second = json.loads(a.data)["result"], json.loads(b.data)["result"]
    assert first["speaker_name"] == "Adam" and first["scenario"] == "ancient_rome"
    assert second["speaker_name"] == "Professor Hassan" and second["scenario"] == "classroom"


def _stream_with(monkeypatch, chunks):
    calls = []

    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            for text in chunks:
                yield json.dumps({"message": {"content": text}}).encode()
            yield b'{"done":true}'

    def generate(url, **kwargs):
        calls.append(kwargs["json"])
        return Upstream()
    monkeypatch.setattr("app.requests.post", generate)
    return calls


def test_one_sentence_reference_answer_stops_inside_ollama(monkeypatch):
    # Ollama strips the matched stop sequence, so the full stop is missing here.
    calls = _stream_with(monkeypatch, ["Aqueducts carried water by gravity", " along a gentle downhill slope"])
    response = create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": "How did aqueducts carry water without pumps?", "scenario": "ancient_rome"})
    packets = [json.loads(line) for line in response.data.splitlines()]
    result = packets[-1]["result"]
    assert calls[0]["options"]["stop"] == [". ", "! ", "? ", ".\n", "!\n", "?\n"]
    assert result["response_source"] == "ollama"
    assert result["response"] == "Aqueducts carried water by gravity along a gentle downhill slope."


def test_one_sentence_mode_keeps_existing_terminal_punctuation(monkeypatch):
    _stream_with(monkeypatch, ["Aqueducts relied on gravity and a gentle downhill slope!"])
    response = create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": "How did aqueducts carry water without pumps?", "scenario": "ancient_rome"})
    result = [json.loads(line) for line in response.data.splitlines()][-1]["result"]
    assert result["response"] == "Aqueducts relied on gravity and a gentle downhill slope!"


def test_ordinary_streamed_answers_are_not_cut_to_one_sentence(monkeypatch):
    calls = _stream_with(monkeypatch, ["A blue feather", " can tell a story.", " What caught your eye?"])
    create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": "A blue feather caught my eye today", "scenario": "museum", "speaker_id": "orion"})
    assert "stop" not in calls[0]["options"]


def test_long_first_sentence_is_voiced_from_its_first_clause(monkeypatch):
    _stream_with(monkeypatch, ["When the volcano erupted in AD 79,", " ash buried Pompeii and Herculaneum within hours.",
                               " Their streets survive today, and so do many shops."])
    response = create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": "I had a long day at work today", "scenario": "cafe", "speaker_id": "maya"})
    events = [json.loads(line) for line in response.get_data(as_text=True).splitlines()]
    sentences = [e["text"] for e in events if e["event"] == "sentence"]
    assert sentences[0] == "When the volcano erupted in AD 79,"
    assert sentences[1] == "ash buried Pompeii and Herculaneum within hours."
    # Only the first sentence is split; later clauses stay whole.
    assert sentences[2] == "Their streets survive today, and so do many shops."
