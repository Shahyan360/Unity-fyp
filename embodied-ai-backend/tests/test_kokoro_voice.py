import io
import wave

from flask import Flask

import neural_voice
from neural_voice import KOKORO_VOICES, KokoroEngine, kokoro_voice_for, speakable, wav_bytes


def test_each_character_has_a_distinct_kokoro_voice_and_legacy_labels_map():
    assert len(set(KOKORO_VOICES.values())) == len(KOKORO_VOICES)
    assert kokoro_voice_for("maya", "") == "af_heart"
    assert kokoro_voice_for("", "p227") == KOKORO_VOICES["theo"]
    stranger = kokoro_voice_for("roman_resident_3", "", "Baker")
    assert stranger == kokoro_voice_for("roman_resident_3", "", "Baker")
    assert stranger not in KOKORO_VOICES.values()


def test_people_never_borrow_a_guide_voice_and_keep_their_gender():
    from neural_voice import KOKORO_FEMALE_POOL, KOKORO_MALE_POOL
    guides = set(KOKORO_VOICES.values())
    for name in ("Gaius the baker", "Roman guard", "Julia", "Café guest", "Visitor 4", "Marcus"):
        male = kokoro_voice_for("", "p226", name)
        female = kokoro_voice_for("", "p229", name)
        assert male in KOKORO_MALE_POOL and female in KOKORO_FEMALE_POOL
        assert male not in guides and female not in guides
    # The guide itself (no person name) keeps the guide voice.
    assert kokoro_voice_for("", "p226", "") == KOKORO_VOICES["kai"]
    assert kokoro_voice_for("orion", "p226", "Omar") == KOKORO_VOICES["orion"]


def test_speakable_spells_out_prices_dates_and_tags():
    assert speakable("A Karak chai is Rs 250.") == "A Karak chai is 250 rupees."
    assert speakable("Rs. 1,200 total") == "1,200 rupees total"
    assert "B C E" in speakable("Rosetta Stone, 196 BCE")
    assert "A D 80" in speakable("It opened in AD 80")
    assert speakable("<b>H<sub>2</sub>O</b> & salt") == "H 2 O and salt"


def test_wav_bytes_trims_silence_and_is_16_bit_mono():
    samples = [0.0] * 2400 + [0.5, -0.5] * 1200 + [0.0] * 24000
    with wave.open(io.BytesIO(wav_bytes(samples, 24000))) as audio:
        assert audio.getnchannels() == 1 and audio.getsampwidth() == 2 and audio.getframerate() == 24000
        assert audio.getnframes() < 2400 + 2400 + 3500


class FakeKokoro:
    def __init__(self, *args):
        self.calls = []

    def create(self, text, voice, speed=1.0, lang="en-us", is_phonemes=False):
        self.calls.append((text, voice, round(speed, 2), lang))
        return [0.3] * 24000, 24000


def fast_engine(tmp_path, monkeypatch):
    (tmp_path / "kokoro-v1.0.int8.onnx").touch()
    (tmp_path / "voices-v1.0.bin").touch()
    engine = KokoroEngine(tmp_path)
    fake = FakeKokoro()
    monkeypatch.setattr(KokoroEngine, "session", lambda self, Kokoro: (fake, "cpu"))
    import sys, types
    monkeypatch.setitem(sys.modules, "kokoro_onnx", types.SimpleNamespace(Kokoro=FakeKokoro))
    return engine, fake


def test_kokoro_serves_character_voice_and_reports_engine(tmp_path, monkeypatch):
    engine, fake = fast_engine(tmp_path, monkeypatch)
    engine.load()
    assert engine.ready and engine.device == "cpu"
    app = Flask(__name__)
    app.config["TESTING"] = True
    monkeypatch.setattr(neural_voice, "KokoroEngine", lambda home: engine)
    neural_voice.register_neural_voice(app)
    client = app.test_client()
    config = client.get("/speech/config").get_json()
    assert config["engine"] == "kokoro" and config["ready"] is True
    response = client.post("/speech/synthesize", json={"text": "Bonjour.", "speaker": "p229", "speaker_id": "maya"})
    assert response.status_code == 200
    assert response.headers["X-Lumen-Speech-Engine"] == "kokoro" and response.headers["X-Lumen-Voice"] == "af_heart"
    assert fake.calls[-1] == ("Bonjour.", "af_heart", 1.03, "en-us")
    client.post("/speech/synthesize", json={"text": "Right then.", "speaker": "p227"})
    assert fake.calls[-1][1:] == ("bm_george", .97, "en-gb")


def test_slow_machine_keeps_the_faster_voice(tmp_path, monkeypatch):
    engine, _ = fast_engine(tmp_path, monkeypatch)
    ticks = [0.0, 5.0, 5.0, 10.0]  # both timing runs: five seconds for one second of audio
    monkeypatch.setattr(neural_voice.time, "perf_counter", lambda: ticks.pop(0) if ticks else 100.0)
    engine.load()
    assert not engine.ready and engine.too_slow and engine.rtf == 5.0
    assert "faster voice" in engine.error
    calls = len(_.calls)
    engine.load()  # later config polls must not reload a voice measured too slow
    assert len(_.calls) == calls and not engine.ready


def test_backend_start_loads_the_voice_before_the_first_poll(tmp_path, monkeypatch):
    engine, _ = fast_engine(tmp_path, monkeypatch)
    monkeypatch.setattr(neural_voice, "KokoroEngine", lambda home: engine)
    app = Flask(__name__)
    app.config["CONVERSATION_PROVIDER"] = "local"
    neural_voice.register_neural_voice(app)
    for _ in range(200):
        if engine.ready:
            break
        import time
        time.sleep(.01)
    assert engine.ready
    assert app.test_client().get("/speech/config").get_json()["engine"] == "kokoro"


def test_config_reports_loading_while_the_voice_warms(tmp_path, monkeypatch):
    import threading
    engine, _ = fast_engine(tmp_path, monkeypatch)
    release = threading.Event()
    original = engine._load
    monkeypatch.setattr(engine, "_load", lambda: (release.wait(5), original()))
    monkeypatch.setattr(neural_voice, "KokoroEngine", lambda home: engine)
    app = Flask(__name__)
    neural_voice.register_neural_voice(app)
    client = app.test_client()
    assert client.get("/speech/config").get_json() == {"engine": "piper", "ready": False, "loading": True}
    release.set()
    for _ in range(200):
        if engine.ready:
            break
        import time
        time.sleep(.01)
    assert client.get("/speech/config").get_json()["engine"] == "kokoro"


def test_one_slow_start_up_run_keeps_the_natural_voice(tmp_path, monkeypatch):
    engine, _ = fast_engine(tmp_path, monkeypatch)
    ticks = [0.0, 5.0, 5.0, 5.5]  # a busy first run, then half a second for one second of audio
    monkeypatch.setattr(neural_voice.time, "perf_counter", lambda: ticks.pop(0) if ticks else 100.0)
    engine.load()
    assert engine.ready and not engine.too_slow and engine.rtf == 0.5


def test_kokoro_inference_always_runs_on_one_resident_thread(tmp_path, monkeypatch):
    # CUDA handles are per thread; Flask's per-request threads must not each pay for new ones.
    import threading

    engine, fake = fast_engine(tmp_path, monkeypatch)
    seen = set()
    original = fake.create

    def create(*args, **kwargs):
        seen.add(threading.get_ident())
        return original(*args, **kwargs)

    fake.create = create
    engine.load()
    callers = [threading.Thread(target=engine.synthesize, args=(f"Line {i}.", "am_michael")) for i in range(3)]
    for caller in callers:
        caller.start()
    for caller in callers:
        caller.join()
    assert len(fake.calls) >= 5 and len(seen) == 1
    assert threading.get_ident() not in seen


def test_fixed_replies_are_voiced_once_and_then_served_from_cache(tmp_path, monkeypatch):
    from neural_voice import speech_chunks
    from personas import HOST_LINES
    engine, fake = fast_engine(tmp_path, monkeypatch)
    engine.load()
    intro = HOST_LINES["kai"][1]
    warmed = engine.prewarm([(intro, KOKORO_VOICES["kai"], 1.04)])
    pieces = speech_chunks(intro)
    assert warmed == len(pieces) and len(pieces) >= 2
    calls = len(fake.calls)
    for piece in pieces:
        engine.synthesize(piece, KOKORO_VOICES["kai"], 1.04)
    assert len(fake.calls) == calls  # every piece came from the cache


def test_first_spoken_piece_is_a_short_opening_clause():
    from neural_voice import speech_chunks
    pieces = speech_chunks("Gravity pulls things together, and on Earth it makes a dropped ball speed up by about ten metres per second every second.")
    assert pieces[0] == "Gravity pulls things together,"
    assert " ".join(pieces).split() == "Gravity pulls things together, and on Earth it makes a dropped ball speed up by about ten metres per second every second.".split()
