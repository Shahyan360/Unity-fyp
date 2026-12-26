"use client";

/**
 * Kokoro-82M neural voices, running entirely in the browser (WebAssembly, in a
 * worker). The model (~90 MB) is fetched once from Hugging Face and cached.
 * If a device can't synthesise faster than real time, guides use the
 * browser's own voices instead so replies never lag.
 */

export type VoiceState = "idle" | "loading" | "ready" | "slow" | "error";
type Listener = (state: VoiceState, progress: number) => void;
type Reply = { type: string; wav?: ArrayBuffer; rtf?: number };

let worker: Worker | null = null;
let state: VoiceState = "idle";
let progress = 0;
let nextId = 1;
const pending = new Map<number, (reply: Reply | null) => void>();
const listeners = new Set<Listener>();
const files = new Map<string, { loaded: number; total: number }>();
let loading: Promise<boolean> | null = null;

const emit = () => listeners.forEach((l) => l(state, progress));
const setState = (next: VoiceState) => {
  state = next;
  emit();
};

export const kokoroState = () => state;
export function onKokoro(listener: Listener) {
  listeners.add(listener);
  return () => void listeners.delete(listener);
}

function ensureWorker() {
  if (worker) return worker;
  worker = new Worker(new URL("./kokoro.worker.ts", import.meta.url), { type: "module" });
  worker.onmessage = (event) => {
    const data = event.data;
    if (data.type === "progress") {
      files.set(data.file ?? "model", { loaded: data.loaded, total: data.total });
      let loaded = 0, total = 0;
      for (const f of files.values()) {
        loaded += f.loaded;
        total += f.total;
      }
      progress = total ? loaded / total : 0;
      emit();
      return;
    }
    const resolve = pending.get(data.id);
    if (!resolve) return;
    pending.delete(data.id);
    resolve(data.type === "error" ? null : data);
  };
  worker.onerror = () => {
    setState("error");
    for (const resolve of pending.values()) resolve(null);
    pending.clear();
  };
  return worker;
}

function send(message: Record<string, unknown>): Promise<Reply | null> {
  const id = nextId++;
  return new Promise((resolve) => {
    pending.set(id, resolve);
    ensureWorker().postMessage({ ...message, id });
  });
}

/** Approximate download for the neural voice model (model_quantized.onnx). */
export const STUDIO_VOICES_MB = 88;

/**
 * Neural voices are optional. They download automatically only when the visitor
 * opted in, or on a fast, unmetered desktop connection; everyone else hears the
 * browser's own voices straight away and can switch studio voices on in Settings.
 */
export function shouldAutoLoadVoices(): boolean {
  if (typeof navigator === "undefined") return false;
  let pref: string | undefined;
  try {
    pref = JSON.parse(localStorage.getItem("lumen.prefs") ?? "{}")?.studioVoices;
  } catch {
    pref = undefined;
  }
  if (pref === "on") return true;
  if (pref === "off") return false;
  const nav = navigator as Navigator & { connection?: { saveData?: boolean; effectiveType?: string; downlink?: number }; deviceMemory?: number };
  const c = nav.connection;
  if (c?.saveData) return false;
  if (c?.effectiveType && c.effectiveType !== "4g") return false;
  if (typeof c?.downlink === "number" && c.downlink > 0 && c.downlink < 5) return false;
  if (/Mobi|Android|iPhone|iPad/i.test(navigator.userAgent)) return false;
  if (nav.deviceMemory && nav.deviceMemory < 4) return false;
  return true;
}

/** Starts loading the voice model. Resolves true once neural voices are usable. */
export function loadKokoro(): Promise<boolean> {
  if (state === "ready") return Promise.resolve(true);
  if (loading) return loading;
  if (typeof Worker === "undefined" || typeof WebAssembly === "undefined") return Promise.resolve(false);
  setState("loading");
  loading = send({ type: "load" }).then((reply) => {
    if (!reply) {
      loading = null;
      setState("error");
      return false;
    }
    progress = 1;
    const fast = (reply.rtf ?? 0) < 0.85;
    setState(fast ? "ready" : "slow");
    return fast;
  });
  return loading;
}

export async function kokoroSpeak(text: string, voice: string, speed = 1): Promise<Blob | null> {
  if (state !== "ready") return null;
  const started = performance.now();
  const reply = await send({ type: "speak", text, voice, speed });
  // A device that falls far behind (another heavy tab, power saving) switches to browser voices.
  if (performance.now() - started > 8000 && text.length < 220) setState("slow");
  return reply?.wav && reply.wav.byteLength ? new Blob([reply.wav], { type: "audio/wav" }) : null;
}
