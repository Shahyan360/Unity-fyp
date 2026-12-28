"""Configured speech: resident local voice or bounded Gemini TTS requests."""
import sys
import json
import atexit
import os
import queue
import subprocess
import threading
import time
import uuid
from collections import OrderedDict
from contextlib import contextmanager, nullcontext
from concurrent.futures import ThreadPoolExecutor
import wave
import requests
from pathlib import Path

from flask import jsonify, request, Response


import io
import re

# Kokoro-82M voices per character (https://huggingface.co/hexgrad/Kokoro-82M).
KOKORO_VOICES = {"kai": "am_michael", "orion": "bm_fable", "theo": "bm_george", "aurelius": "am_fenrir",
                 "lucius": "bm_daniel", "maya": "af_heart"}
VCTK_TO_CHARACTER = {"p226": "kai", "p237": "orion", "p227": "theo", "p245": "aurelius", "p243": "lucius", "p229": "maya"}
# People the visitor talks to in the worlds get a stable voice of their own,
# never one of the guides' voices, so a resident never sounds like the guide.
KOKORO_MALE_POOL = ("am_puck", "am_eric", "am_liam", "bm_lewis", "am_onyx", "am_echo", "am_adam")
KOKORO_FEMALE_POOL = ("af_bella", "bf_emma", "af_nicole", "af_sarah", "bf_isabella", "af_aoede", "bf_lily")
KOKORO_POOL = KOKORO_MALE_POOL + KOKORO_FEMALE_POOL
# Unity labels a person's voice p229 when it should be female, p226 otherwise.
FEMALE_SPEAKER_LABELS = {"p229"}
KOKORO_SPEED = {"theo": .97, "orion": .95, "lucius": .96, "maya": 1.03, "kai": 1.04, "aurelius": 1.0}


def _stable_index(key: str, size: int) -> int:
    return sum((i + 1) * ord(c) for i, c in enumerate(key)) % size


def kokoro_voice_for(speaker_id: str, speaker_label: str, object_name: str = "") -> str:
    character = (speaker_id or "").lower().strip()
    if character in KOKORO_VOICES:
        return KOKORO_VOICES[character]
    person = (object_name or "").strip()
    if person and person.lower() not in {"guide", "your guide"}:
        pool = KOKORO_FEMALE_POOL if speaker_label in FEMALE_SPEAKER_LABELS else KOKORO_MALE_POOL
        return pool[_stable_index(person.lower(), len(pool))]
    character = VCTK_TO_CHARACTER.get(speaker_label, character)
    if character in KOKORO_VOICES:
        return KOKORO_VOICES[character]
    return KOKORO_VOICES["kai"]


def kokoro_speed_for(character: str, object_name: str = "") -> float:
    if character in KOKORO_SPEED:
        return KOKORO_SPEED[character]
    person = (object_name or "").strip().lower()
    # A small, stable pace difference so two residents sharing a pool voice still differ.
    return (0.94, 0.97, 1.0, 1.03, 1.06)[_stable_index(person, 5)] if person else 1.0


def speech_chunks(text: str, minimum_words: int = 6, split_above_words: int = 12) -> list[str]:
    """Mirror of SpeechOutputController.SpeechChunks in the player, so replies voiced
    ahead of time are found in the cache under the same pieces the player requests."""
    chunks: list[str] = []
    for sentence in re.split(r"(?<=[.!?])\s+", text.strip()):
        if not sentence.strip():
            continue
        if len(sentence.split(" ")) <= split_above_words:
            chunks.append(sentence.strip())
            continue
        current = ""
        for clause in re.split(r"(?<=[,;:\u2014])\s+", sentence):
            current = (current + " " if current else "") + clause.strip()
            if len(current.split(" ")) >= minimum_words:
                chunks.append(current)
                current = ""
        if current:
            if chunks and len(current.split(" ")) < 3:
                chunks[-1] += " " + current
            else:
                chunks.append(current)
    if not chunks:
        chunks.append(text.strip())
    merged: list[str] = []
    for chunk in chunks:
        if merged and len(merged[-1].split(" ")) + len(chunk.split(" ")) <= split_above_words:
            merged[-1] += " " + chunk
        else:
            merged.append(chunk)
    first = re.match(r"^((?:\S+\s+){2,6}?\S+[,;:\u2014])\s+(.+)$", merged[0]) if merged else None
    if first and len(first.group(2).split(" ")) >= 3:
        merged[0:1] = [first.group(1), first.group(2)]
    return merged


def speakable(text: str) -> str:
    """Spell out the few written forms the phonemiser reads badly."""
    text = re.sub(r"\bRs\.?\s?(\d[\d,]*)", r"\1 rupees", text)
    text = re.sub(r"\b(\d+)\s?BCE\b", r"\1 B C E", text)
    text = re.sub(r"\b(\d+)\s?CE\b", r"\1 C E", text)
    text = re.sub(r"\bAD\s?(\d+)", r"A D \1", text)
    text = re.sub(r"\bc\.\s?(\d)", r"around \1", text)
    text = re.sub(r"\bH2O\b|H<sub>2</sub>O", "H 2 O", text)
    text = re.sub(r"<[^>]{1,40}>", "", text)  # stray rich-text tags
    text = text.replace("&", " and ").replace("—", ", ").replace("–", " to ").replace("·", ", ")
    return re.sub(r"\s+", " ", text).strip()


def wav_bytes(samples, rate: int) -> bytes:
    import numpy as np
    pcm = np.clip(np.asarray(samples, dtype=np.float32), -1, 1)
    # Trim leading/trailing near-silence so playback starts immediately.
    loud = np.flatnonzero(np.abs(pcm) > .01)
    if loud.size:
        pcm = pcm[max(0, loud[0] - int(rate * .02)): loud[-1] + int(rate * .12)]
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes((pcm * 32767).astype("<i2").tobytes())
    return buffer.getvalue()


class KokoroEngine:
    """Resident Kokoro-82M ONNX voice. Loaded once, shared by every character."""

    def __init__(self, home: Path | None):
        self.home = home
        self.model = self.voices = None
        if home is not None:
            for name in (os.getenv("LUMEN_KOKORO_MODEL", ""), "kokoro-v1.0.int8.onnx", "kokoro-v1.0.fp16.onnx", "kokoro-v1.0.onnx"):
                if name and (home / name).is_file():
                    self.model = home / name
                    break
            self.voices = home / "voices-v1.0.bin" if (home / "voices-v1.0.bin").is_file() else None
        self.engine = None
        self.error = ""
        self.device = ""
        self.rtf = 0.0
        self.too_slow = False
        self.lock = threading.Lock()
        self.load_guard = threading.Lock()
        # ONNX Runtime's CUDA provider keeps cuDNN/cuBLAS handles per thread. Flask
        # serves each request on a new thread, which re-created them every time
        # (about +0.9 s per sentence). One resident worker thread reuses them.
        self.worker = ThreadPoolExecutor(max_workers=1, thread_name_prefix="kokoro")
        # Fixed replies (greetings, introductions) are voiced once and kept, so the
        # first thing a visitor hears starts at once instead of after synthesis.
        self.cache: OrderedDict[tuple[str, str, float], bytes] = OrderedDict()
        self.cache_limit = 160
        self.live_requests = 0

    @contextmanager
    def give_way(self):
        """Pause ahead-of-time voicing while a live answer is written: the local
        model and this voice share one GPU."""
        with self.lock:
            self.live_requests += 1
        try:
            yield
        finally:
            with self.lock:
                self.live_requests -= 1

    def has_cached(self, text: str, voice: str, speed: float = 1.0) -> bool:
        with self.lock:
            return (speakable(text), voice, round(speed, 3)) in self.cache

    def cached_line_for(self, character: str, text: str) -> bool:
        """True when this guide's line is voiced already, so playing it costs no synthesis."""
        voice = KOKORO_VOICES.get(character)
        return bool(voice) and self.ready and self.has_cached(text, voice, kokoro_speed_for(character))

    @property
    def available(self) -> bool:
        return self.model is not None and self.voices is not None

    @property
    def ready(self) -> bool:
        return self.engine is not None

    def load(self) -> None:
        # A machine measured too slow keeps the faster voice: reloading every
        # poll would hold the CPU for no benefit.
        if self.engine is not None or self.too_slow or not self.available or not self.load_guard.acquire(blocking=False):
            return
        try:
            self.worker.submit(self._load).result()
        finally:
            self.load_guard.release()

    def _load(self) -> None:
        try:
            from kokoro_onnx import Kokoro
            engine, self.device = self.session(Kokoro)
            engine.create("Ready.", voice="af_heart", speed=1.0, lang="en-us")
            # Measure this machine: a voice that cannot keep up with playback
            # makes conversations feel slower than a plainer, faster voice.
            # Keep the better of two runs, so one busy moment at start-up (the
            # local model warming, for example) does not cost the whole session
            # its natural voice.
            runs = []
            for _ in range(2):
                started = time.perf_counter()
                samples, rate = engine.create("Welcome back. Shall we look at the next exhibit together?", voice="am_michael", lang="en-us")
                runs.append((time.perf_counter() - started) / max(.1, len(samples) / rate))
            self.rtf = round(min(runs), 3)
            # The player speaks a reply clause by clause and synthesises the next
            # clause while one plays, so a voice a little slower than real time
            # still sounds continuous. Measured on the development PC: 0.18-0.24
            # on its NVIDIA GPU, about 0.39 on its CPU alone.
            limit = float(os.getenv("LUMEN_KOKORO_MAX_RTF", "1.2"))
            self.too_slow = self.rtf > limit and os.getenv("LUMEN_VOICE_ENGINE", "").lower() != "kokoro"
            if self.too_slow:
                self.error = f"Kokoro runs at {self.rtf}x real time on {self.device}; using the faster voice."
            else:
                self.engine = engine
        except Exception as exc:  # optional dependency: never block chat
            self.error = f"{type(exc).__name__}: {exc}"[:200]

    def session(self, Kokoro):
        """Prefer the NVIDIA GPU (fp16 model) and fall back to the CPU (int8 model)."""
        try:
            import onnxruntime as ort
            if "CUDAExecutionProvider" in ort.get_available_providers() and os.getenv("LUMEN_KOKORO_DEVICE", "").lower() != "cpu":
                ort.preload_dlls()
                model = self.home / "kokoro-v1.0.fp16.onnx"
                if not model.is_file():
                    model = self.model
                options = ort.SessionOptions()
                options.log_severity_level = 3
                session = ort.InferenceSession(str(model), sess_options=options, providers=[
                    ("CUDAExecutionProvider", {"arena_extend_strategy": "kSameAsRequested", "cudnn_conv_algo_search": "HEURISTIC"}),
                    "CPUExecutionProvider"])
                if "CUDAExecutionProvider" in session.get_providers():
                    return Kokoro.from_session(session, str(self.voices)), "cuda"
        except Exception:
            pass
        return Kokoro(str(self.model), str(self.voices)), "cpu"

    def synthesize(self, text: str, voice: str, speed: float = 1.0, live: bool = True) -> bytes:
        prepared = speakable(text)
        key = (prepared, voice, round(speed, 3))
        with self.lock:
            cached = self.cache.get(key)
            if cached is not None:
                self.cache.move_to_end(key)
                return cached
        lang = "en-gb" if voice.startswith(("bf_", "bm_")) else "en-us"
        with (self.give_way() if live else nullcontext()):
            samples, rate = self.worker.submit(self.engine.create, prepared, voice=voice, speed=speed, lang=lang).result(timeout=30)
        audio = wav_bytes(samples, rate)
        with self.lock:
            self.cache[key] = audio
            while len(self.cache) > self.cache_limit:
                self.cache.popitem(last=False)
        return audio

    def prewarm(self, lines: list[tuple[str, str, float]]) -> int:
        """Voice fixed replies ahead of time, one piece at a time, giving way to any live request."""
        done = 0
        for text, voice, speed in lines:
            for piece in speech_chunks(text):
                if not self.ready:
                    return done
                while self.live_requests:
                    time.sleep(.25)
                try:
                    self.synthesize(piece, voice, speed, live=False)
                    done += 1
                except Exception:
                    return done
        return done


def find_kokoro_home() -> Path | None:
    if os.getenv("LUMEN_VOICE_ENGINE", "").lower() == "piper":
        return None
    for candidate in (os.getenv("LUMEN_KOKORO_HOME", ""), str(Path(__file__).resolve().parent.parent / "Runtime" / "Kokoro")):
        if candidate and Path(candidate).is_dir():
            return Path(candidate)
    return None


def register_neural_voice(app):
    kokoro = KokoroEngine(find_kokoro_home())
    app.extensions["lumen_kokoro"] = kokoro
    root = Path(os.getenv("LUMEN_PIPER_HOME", str(Path(__file__).resolve().parent.parent / "Runtime" / "Piper")))
    executable = root / "piper" / "piper.exe"
    model = root / "voices" / "en_GB-vctk-medium.onnx"
    output = Path(__file__).resolve().parent / "runtime" / ("neural-speech-" + uuid.uuid4().hex + ".wav")
    # Voice files are optional, and an interrupted installation must not stop chat.
    speakers = {}
    try:
        config = json.loads(Path(str(model) + ".json").read_text(encoding="utf-8"))
        mapping = config.get("speaker_id_map") if isinstance(config, dict) else None
        if isinstance(mapping, dict) and mapping and all(
            isinstance(label, str) and type(number) is int and number >= 0
            for label, number in mapping.items()
        ):
            speakers = mapping
    except (OSError, ValueError):
        pass
    lock = threading.Lock()
    # Allow a new turn while a cancelled client's cloud request finishes.
    cloud_slots = threading.BoundedSemaphore(2)
    local_slots = threading.BoundedSemaphore(2)
    state = {"process": None, "reader": None, "ready": False}
    completed = queue.Queue(maxsize=4)
    warm_guard = threading.Lock()
    next_warm_attempt = [0.0]

    def stop():
        process = state["process"]
        state.update(process=None, ready=False)
        if process is not None and process.poll() is None:
            process.kill()
            process.wait(timeout=3)
        reader = state.get("reader")
        if reader is not None:
            reader.join(timeout=1)
        while not completed.empty():
            try:
                completed.get_nowait()
            except queue.Empty:
                break
        output.unlink(missing_ok=True)

    def read_output(process):
        for line in process.stdout:
            if line.strip():
                try:
                    completed.put_nowait(line.strip())
                except queue.Full:
                    return

    def synthesize(text, speaker="p226"):
        process = state["process"]
        process.stdin.write(json.dumps({"text": text, "speaker_id": speakers.get(speaker, 95)}) + "\n")
        process.stdin.flush()
        completed.get(timeout=12)
        return output.read_bytes()

    def warm():
        if not warm_guard.acquire(blocking=False):
            return
        try:
            if state["ready"] or time.monotonic() < next_warm_attempt[0]:
                return
            warm_once()
        finally:
            next_warm_attempt[0] = time.monotonic() + 5
            warm_guard.release()

    def warm_once():
        if not speakers or not executable.is_file() or not model.is_file():
            return
        with lock:
            try:
                output.parent.mkdir(parents=True, exist_ok=True)
                state["process"] = subprocess.Popen(
                    [str(executable), "--model", str(model), "--json-input", "--output_file", str(output)],
                    stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                    text=True, encoding="utf-8", creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
                    cwd=str(executable.parent))
                reader = threading.Thread(target=read_output, args=(state["process"],), daemon=True)
                state["reader"] = reader
                reader.start()
                synthesize("Ready.")
                state["ready"] = True
            except (OSError, queue.Empty, subprocess.SubprocessError):
                stop()

    warming = threading.Lock()

    def warm_voices():
        # Piper is only the fallback: it loads when Kokoro is missing or fails.
        if not warming.acquire(blocking=False):
            return
        try:
            kokoro.load()
            if not kokoro.ready:
                warm()
        finally:
            warming.release()
        if kokoro.ready and not app.config.get("TESTING"):
            prewarm_fixed_replies()

    def prewarm_fixed_replies():
        try:
            from personas import HOST_LINES, THINKING_LINES
        except Exception:
            return
        # The short acknowledgements first, each guide's first line before any second
        # line: a guide's first question uses its first line.
        thinking = [(character, texts) for character, texts in THINKING_LINES.items() if character in KOKORO_VOICES]
        lines = [(texts[turn], KOKORO_VOICES[character], kokoro_speed_for(character))
                 for turn in range(max(len(texts) for _, texts in thinking)) for character, texts in thinking if turn < len(texts)]
        for character, texts in HOST_LINES.items():
            if character in KOKORO_VOICES:
                lines += [(text, KOKORO_VOICES[character], kokoro_speed_for(character)) for text in texts]
        lines.append(("I’m good, thanks! How about you? How’s your day going?", KOKORO_VOICES["kai"], kokoro_speed_for("kai")))
        kokoro.prewarm(lines)

    # Load the voice with the backend, not at the player's first poll, so the
    # first reply of a session is not read by the Windows fallback voice.
    if not app.config.get("TESTING") and app.config.get("CONVERSATION_PROVIDER") != "hybrid":
        threading.Thread(target=warm_voices, daemon=True, name="Neural voice warmup").start()

    @app.get("/speech/config")
    def config():
        if app.config.get("CONVERSATION_PROVIDER") == "hybrid":
            from gemini_speech import api_key, model_name
            return jsonify(engine="gemini-tts", ready=bool(api_key()), model=model_name())
        # A transient startup failure (for example memory pressure) must not
        # leave the local voice disabled for the remainder of the session.
        if kokoro.ready:
            return jsonify(engine="kokoro", ready=True, voices=KOKORO_VOICES)
        if not app.config.get("TESTING") and not state["ready"] and not warming.locked():
            threading.Thread(target=warm_voices, daemon=True).start()
        # "loading" lets the player wait a few seconds for the natural voice.
        return jsonify(engine="piper", ready=state["ready"], loading=warming.locked())

    @app.get("/speech/voices")
    def voices():
        return jsonify(engine="kokoro" if kokoro.ready else "piper" if state["ready"] else "unavailable",
                       characters=KOKORO_VOICES, kokoro_available=kokoro.available, kokoro_error=kokoro.error,
                       kokoro_device=kokoro.device, kokoro_rtf=kokoro.rtf)

    @app.post("/speech/synthesize")
    def speech():
        payload = request.get_json(silent=True)
        text = payload.get("text") if isinstance(payload, dict) else None
        if not isinstance(text, str) or not text.strip() or len(text) > 2000:
            return jsonify(error="Supply 1 to 2000 text characters."), 400
        if app.config.get("CONVERSATION_PROVIDER") == "hybrid":
            if not cloud_slots.acquire(blocking=False):
                return jsonify(error="Speech synthesis is busy."), 503
            try:
                from gemini_speech import synthesize as cloud_synthesize
                audio = cloud_synthesize(text, str(payload.get("speaker_id", ""))[:80],
                    str(payload.get("object_name", ""))[:100], str(payload.get("voice_name", ""))[:40])
                return Response(audio, mimetype="audio/wav", headers={"X-Lumen-Speech-Engine": "gemini-tts"})
            except (requests.RequestException, ValueError, KeyError, TypeError, wave.Error, EOFError):
                # Provider exception messages can contain request URLs or keys.
                return jsonify(error="Gemini speech is unavailable. The local answer is still available."), 503
            finally:
                cloud_slots.release()
        if kokoro.ready:
            if not local_slots.acquire(timeout=6):
                return jsonify(error="Neural voice is busy. Please try again."), 503
            try:
                speaker_id = str(payload.get("speaker_id", ""))[:80]
                voice = str(payload.get("voice", "")) if str(payload.get("voice", "")) in set(KOKORO_VOICES.values()) | set(KOKORO_POOL) else \
                    kokoro_voice_for(speaker_id, str(payload.get("speaker", "")), str(payload.get("object_name", ""))[:100])
                person = str(payload.get("object_name", ""))[:100]
                character = speaker_id if speaker_id in KOKORO_VOICES else \
                    "" if person.strip() else VCTK_TO_CHARACTER.get(str(payload.get("speaker", "")), "")
                synth_started = time.perf_counter()
                audio = kokoro.synthesize(text, voice, kokoro_speed_for(character, person))
                print(f"[timing] kokoro words={len(text.split())} synth_ms={round((time.perf_counter() - synth_started) * 1000)}",
                      file=sys.stderr, flush=True)
                return Response(audio, mimetype="audio/wav",
                                headers={"X-Lumen-Speech-Engine": "kokoro", "X-Lumen-Voice": voice})
            except Exception as exc:  # fall through to Piper below
                kokoro.error = f"{type(exc).__name__}: {exc}"[:200]
            finally:
                local_slots.release()
        if not state["ready"] or not local_slots.acquire(blocking=False):
            return jsonify(error="Neural voice is warming or busy."), 503
        acquired = False
        try:
            # A cancelled turn may still be finishing in Piper. Let its one
            # replacement wait briefly instead of changing character voices.
            acquired = lock.acquire(timeout=5)
            if not acquired:
                return jsonify(error="Neural voice is busy. Please try again."), 503
            if not state["ready"] or state["process"] is None or state["process"].poll() is not None:
                return jsonify(error="Neural voice is restarting. Please try again."), 503
            return Response(synthesize(text, str(payload.get("speaker", "p226"))), mimetype="audio/wav",
                            headers={"X-Lumen-Speech-Engine": "piper"})
        except (OSError, queue.Empty, subprocess.SubprocessError):
            stop()
            threading.Thread(target=warm, daemon=True).start()
            return jsonify(error="Neural voice restarting."), 503
        finally:
            if acquired:
                lock.release()
            local_slots.release()

    atexit.register(stop)
    if not app.config.get("TESTING") and app.config.get("CONVERSATION_PROVIDER") != "hybrid":
        threading.Thread(target=warm_voices, daemon=True, name="Local voice warmup").start()
