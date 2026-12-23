import pytest

from app import create_app


@pytest.mark.parametrize("contents", ["{partial download", "{}", '{"speaker_id_map": []}'])
def test_invalid_optional_voice_config_does_not_disable_chat(tmp_path, monkeypatch, contents):
    voices = tmp_path / "voices"
    voices.mkdir()
    (voices / "en_GB-vctk-medium.onnx.json").write_text(contents, encoding="utf-8")
    monkeypatch.setenv("LUMEN_PIPER_HOME", str(tmp_path))
    client = create_app({"TESTING": True}).test_client()
    assert client.get("/speech/config").get_json()["ready"] is False
    assert client.post("/speech/synthesize", json={"text": "Hello"}).status_code == 503
    result = client.post("/chat", json={"query": "Who are you?", "scenario": "classroom"})
    assert result.status_code == 200
    assert result.get_json()["response_source"] == "local-introduction"


def test_piper_recovers_after_transient_startup_failure(tmp_path, monkeypatch):
    """A failed process start must recover on config polling without a restart."""
    import io
    import json
    from flask import Flask
    import neural_voice

    root = tmp_path
    (root / "piper").mkdir()
    (root / "voices").mkdir()
    (root / "piper" / "piper.exe").touch()
    model = root / "voices" / "en_GB-vctk-medium.onnx"
    model.touch()
    model.with_suffix(model.suffix + ".json").write_text(json.dumps({"speaker_id_map": {"p226": 1}}))
    monkeypatch.setenv("LUMEN_PIPER_HOME", str(root))
    now = [0.0]
    monkeypatch.setattr(neural_voice.time, "monotonic", lambda: now[0])

    class ImmediateThread:
        def __init__(self, target, args=(), **kwargs):
            self.target, self.args = target, args
        def start(self):
            self.target(*self.args)
        def join(self, **kwargs):
            pass

    monkeypatch.setattr(neural_voice.threading, "Thread", ImmediateThread)
    starts = []

    class Process:
        stdin = io.StringIO()
        stdout = ["completed\n"]
        def poll(self):
            return 0

    def start(command, **kwargs):
        starts.append(command)
        if len(starts) == 1:
            raise OSError("temporary process allocation failure")
        from pathlib import Path
        Path(command[-1]).write_bytes(b"test audio")
        return Process()

    monkeypatch.setattr(neural_voice.subprocess, "Popen", start)
    app = Flask(__name__)
    neural_voice.register_neural_voice(app)
    client = app.test_client()
    assert client.get("/speech/config").get_json()["ready"] is False
    assert len(starts) == 1  # cooldown prevents a process storm
    now[0] = 6.0
    assert client.get("/speech/config").get_json()["ready"] is True
    assert len(starts) == 2
