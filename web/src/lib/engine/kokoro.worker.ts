/// <reference lib="webworker" />
import { KokoroTTS } from "kokoro-js";

const MODEL = "onnx-community/Kokoro-82M-v1.0-ONNX";
let tts: Promise<KokoroTTS> | null = null;

type Request = { id: number; type: "load" } | { id: number; type: "speak"; text: string; voice: string; speed: number };

function load() {
  tts ??= KokoroTTS.from_pretrained(MODEL, {
    dtype: "q8",
    device: "wasm",
    progress_callback: (p: { status: string; loaded?: number; total?: number; file?: string }) => {
      if (p.status === "progress" && p.total) postMessage({ type: "progress", file: p.file, loaded: p.loaded, total: p.total });
    },
  }).catch((error) => {
    tts = null;
    throw error;
  });
  return tts;
}

self.onmessage = async (event: MessageEvent<Request>) => {
  const request = event.data;
  try {
    const engine = await load();
    if (request.type === "load") {
      // Measure how fast this device synthesises, so slow machines can fall back.
      const started = performance.now();
      const warm = await engine.generate("Welcome, it's good to see you.", { voice: "af_heart" as never });
      const seconds = warm.audio.length / warm.sampling_rate;
      postMessage({ id: request.id, type: "ready", rtf: (performance.now() - started) / 1000 / Math.max(0.5, seconds) });
      return;
    }
    const audio = await engine.generate(request.text, { voice: request.voice as never, speed: request.speed });
    const wav = audio.toWav();
    postMessage({ id: request.id, type: "audio", wav }, [wav]);
  } catch (error) {
    postMessage({ id: request.id, type: "error", message: (error as Error)?.message ?? String(error) });
  }
};
