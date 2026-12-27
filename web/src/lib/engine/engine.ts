"use client";

import type { MLCEngineInterface } from "@mlc-ai/web-llm";
import type { GuideId, WorldId } from "@/lib/content";
import { offlineAnswer, systemPrompt, type Turn } from "./knowledge";

export type EngineKind = "cloud" | "desktop" | "browser" | "offline";

export interface ChatRequest {
  world: WorldId;
  guide: GuideId;
  query: string;
  history: Turn[];
  focus?: string;
  visitorName?: string;
  signal: AbortSignal;
  onDelta: (text: string) => void;
  onSentence: (text: string) => void;
}

export interface ChatResult {
  text: string;
  source: string;
  firstTokenMs: number | null;
  totalMs: number;
}

/* ---------------------------------------------------------------- utils -- */

/** Emits whole sentences, plus the opening clause of a long first sentence, as text streams in. */
export class SentenceSplitter {
  private buffer = "";
  private spoke = false;
  constructor(private emit: (sentence: string) => void) {}
  push(token: string) {
    if (!this.spoke && /^\s/.test(token) && this.buffer.trim().split(/\s+/).length >= 7 && /\w[,;:—–]$/.test(this.buffer)) {
      this.flush();
    }
    this.buffer += token;
    const match = this.buffer.match(/^([\s\S]*?[.!?]["'’”)]*)(\s+)([\s\S]*)$/);
    if (match && match[1].trim().length > 10) {
      this.emit(match[1].trim());
      this.spoke = true;
      this.buffer = match[3];
    }
  }
  flush() {
    if (this.buffer.trim()) this.emit(this.buffer.trim());
    this.buffer = "";
    this.spoke = true;
  }
}

const RUNTIME_KEY = "lumen.runtime.url";
export const runtimeUrl = () => (typeof localStorage !== "undefined" && localStorage.getItem(RUNTIME_KEY)) || "http://127.0.0.1:5000";
export const setRuntimeUrl = (url: string) => localStorage.setItem(RUNTIME_KEY, url.replace(/\/+$/, ""));

/* -------------------------------------------------------------- desktop -- */

export interface DesktopStatus {
  ok: boolean;
  model?: string;
  voice?: string;
}

export async function probeDesktop(timeoutMs = 1500): Promise<DesktopStatus> {
  try {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), timeoutMs);
    const response = await fetch(runtimeUrl() + "/health", { signal: controller.signal, cache: "no-store" });
    clearTimeout(timer);
    if (!response.ok) return { ok: false };
    const health = await response.json();
    let voice = "";
    try {
      voice = (await (await fetch(runtimeUrl() + "/speech/config", { cache: "no-store" })).json()).engine ?? "";
    } catch {}
    return { ok: health.status === "ok", model: health.model, voice };
  } catch {
    return { ok: false };
  }
}

const sessions = new Map<string, string>();

async function desktopChat(request: ChatRequest): Promise<ChatResult> {
  const started = performance.now();
  let firstToken: number | null = null;
  const world_context = [request.visitorName ? `visitor name=${request.visitorName}` : "", "client=lumen-web"].filter(Boolean).join("; ");
  const response = await fetch(runtimeUrl() + "/chat/stream", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    signal: request.signal,
    body: JSON.stringify({
      query: request.query, scenario: request.world, speaker_id: request.guide, session_id: sessions.get(request.world + request.guide),
      object_name: request.focus ?? "", world_context,
    }),
  });
  if (!response.ok || !response.body) throw new Error(`The desktop runtime answered ${response.status}.`);
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let pending = "";
  let text = "";
  let source = "desktop";
  let sawSentence = false;
  for (;;) {
    const { value, done } = await reader.read();
    if (done) break;
    pending += decoder.decode(value, { stream: true });
    const lines = pending.split("\n");
    pending = lines.pop() ?? "";
    for (const line of lines) {
      if (!line.trim()) continue;
      const event = JSON.parse(line);
      if (event.event === "delta") {
        firstToken ??= performance.now() - started;
        text += event.text;
        request.onDelta(event.text);
      } else if (event.event === "sentence") {
        sawSentence = true;
        request.onSentence(event.text);
      } else if (event.event === "done") {
        const result = event.result;
        if (result.session_id) sessions.set(request.world + request.guide, result.session_id);
        source = result.response_source ?? source;
        if (!text) {
          text = result.response;
          firstToken ??= performance.now() - started;
          request.onDelta(text);
        }
        if (!sawSentence) request.onSentence(result.response);
      } else if (event.event === "error") {
        throw new Error(event.text || "The local model stopped.");
      }
    }
  }
  return { text, source: "desktop:" + source, firstTokenMs: firstToken, totalMs: performance.now() - started };
}

/* ---------------------------------------------------------------- cloud -- */

export interface CloudStatus {
  ok: boolean;
  model?: string;
}

/** Whether the site's hosted model is reachable: answers with no download at all. */
export async function probeCloud(timeoutMs = 20000): Promise<CloudStatus> {
  try {
    const response = await fetch("/api/chat", { cache: "no-store", signal: AbortSignal.timeout(timeoutMs) });
    if (!response.ok) return { ok: false };
    return await response.json();
  } catch {
    // A slow cold start is not a refusal: keep Live AI on. Each question
    // still falls back to verified notes if the call itself fails.
    return { ok: true };
  }
}

/** The site's hosted model refused (not configured, no access or no credit), as opposed to being busy. */
export class CloudRefused extends Error {}

async function cloudChat(request: ChatRequest): Promise<ChatResult> {
  const started = performance.now();
  const response = await fetch("/api/chat", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    signal: request.signal,
    body: JSON.stringify({
      world: request.world, guide: request.guide, query: request.query, history: request.history.slice(-8),
      focus: request.focus, visitorName: request.visitorName,
    }),
  });
  if (!response.ok || !response.body) {
    const detail = await response.json().catch(() => null);
    const message = detail?.error || `The hosted model answered ${response.status}.`;
    throw response.status === 503 ? new CloudRefused(message) : new Error(message);
  }
  const model = response.headers.get("X-Lumen-Model") ?? "hosted";
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  const splitter = new SentenceSplitter(request.onSentence);
  let firstToken: number | null = null;
  let text = "";
  for (;;) {
    const { value, done } = await reader.read();
    if (done) break;
    const token = decoder.decode(value, { stream: true });
    if (!token) continue;
    firstToken ??= performance.now() - started;
    text += token;
    request.onDelta(token);
    splitter.push(token);
  }
  splitter.flush();
  if (!text.trim()) throw new Error("The hosted model returned an empty reply.");
  return { text: text.trim(), source: "cloud:" + model, firstTokenMs: firstToken, totalMs: performance.now() - started };
}

/* -------------------------------------------------------------- browser -- */

export const BROWSER_MODELS = [
  { id: "Qwen3.5-2B-q4f16_1-MLC", fallback: "Qwen3.5-2B-q4f32_1-MLC", label: "Qwen 3.5 · 2B", size: "≈1.6 GB", note: "Best answers. Same model family as the desktop app." },
  { id: "Qwen3.5-0.8B-q4f16_1-MLC", fallback: "Qwen3.5-0.8B-q4f32_1-MLC", label: "Qwen 3.5 · 0.8B", size: "≈0.7 GB", note: "Faster download and lighter on older laptops." },
] as const;

const MODEL_KEY = "lumen.browser.model";
/** The 2B model on capable machines, the 0.8B model on lighter ones. */
const defaultBrowserModel = () => {
  const memory = typeof navigator !== "undefined" ? (navigator as Navigator & { deviceMemory?: number }).deviceMemory ?? 8 : 8;
  return memory >= 8 ? BROWSER_MODELS[0].id : BROWSER_MODELS[1].id;
};
export const browserModelChoice = () => (typeof localStorage !== "undefined" && localStorage.getItem(MODEL_KEY)) || defaultBrowserModel();
export const setBrowserModelChoice = (id: string) => localStorage.setItem(MODEL_KEY, id);

export async function webGpuSupport(): Promise<{ supported: boolean; f16: boolean; reason?: string }> {
  const gpu = (navigator as Navigator & { gpu?: { requestAdapter(): Promise<{ features: Set<string> } | null> } }).gpu;
  if (!gpu) return { supported: false, f16: false, reason: "This browser doesn't support WebGPU. Use a recent Chrome or Edge on desktop." };
  try {
    const adapter = await gpu.requestAdapter();
    if (!adapter) return { supported: false, f16: false, reason: "No compatible graphics adapter was found." };
    return { supported: true, f16: adapter.features.has("shader-f16") };
  } catch {
    return { supported: false, f16: false, reason: "WebGPU could not start on this device." };
  }
}

let browserEngine: Promise<MLCEngineInterface> | null = null;
let loadedModel = "";

export async function hasCachedBrowserModel(): Promise<boolean> {
  try {
    const { hasModelInCache } = await import("@mlc-ai/web-llm");
    const support = await webGpuSupport();
    const choice = BROWSER_MODELS.find((m) => m.id === browserModelChoice()) ?? BROWSER_MODELS[0];
    return await hasModelInCache(support.f16 ? choice.id : choice.fallback);
  } catch {
    return false;
  }
}

export function loadBrowserModel(onProgress: (progress: number, text: string) => void): Promise<MLCEngineInterface> {
  if (browserEngine) return browserEngine;
  browserEngine = (async () => {
    const support = await webGpuSupport();
    if (!support.supported) throw new Error(support.reason);
    const choice = BROWSER_MODELS.find((m) => m.id === browserModelChoice()) ?? BROWSER_MODELS[0];
    const model = support.f16 ? choice.id : choice.fallback;
    const { CreateWebWorkerMLCEngine } = await import("@mlc-ai/web-llm");
    const worker = new Worker(new URL("./webllm.worker.ts", import.meta.url), { type: "module" });
    const engine = await CreateWebWorkerMLCEngine(worker, model, {
      initProgressCallback: (report) => onProgress(report.progress, report.text),
    });
    loadedModel = model;
    return engine;
  })().catch((error) => {
    browserEngine = null;
    throw error;
  });
  return browserEngine;
}

export const browserModelLoaded = () => loadedModel;

async function browserChat(request: ChatRequest): Promise<ChatResult> {
  const started = performance.now();
  const engine = await browserEngine!;
  let firstToken: number | null = null;
  const splitter = new SentenceSplitter(request.onSentence);
  const messages = [
    {
      role: "system" as const,
      content: systemPrompt(request.world, request.guide, request.query, {
        visitorName: request.visitorName, focus: request.focus,
        previous: [...request.history].reverse().find((t) => t.role === "user")?.content,
      }),
    },
    ...request.history.slice(-6),
    { role: "user" as const, content: request.query },
  ];
  const stream = await engine.chat.completions.create({
    messages, stream: true, temperature: 0.3, top_p: 0.9, max_tokens: 180,
    extra_body: { enable_thinking: false },
  } as Parameters<typeof engine.chat.completions.create>[0] & { stream: true });
  let text = "";
  for await (const chunk of stream) {
    if (request.signal.aborted) {
      await engine.interruptGenerate();
      break;
    }
    const token = chunk.choices[0]?.delta?.content ?? "";
    if (!token) continue;
    firstToken ??= performance.now() - started;
    text += token;
    request.onDelta(token);
    splitter.push(token);
  }
  splitter.flush();
  return { text: text.trim(), source: "browser:" + loadedModel, firstTokenMs: firstToken, totalMs: performance.now() - started };
}

/* -------------------------------------------------------------- offline -- */

async function offlineChat(request: ChatRequest): Promise<ChatResult> {
  const started = performance.now();
  const previous = [...request.history].reverse().find((t) => t.role === "user")?.content;
  const text = offlineAnswer(request.world, request.query, request.focus, previous);
  // Reveal at reading pace so the answer feels conversational.
  const words = text.split(/(\s+)/);
  for (const word of words) {
    if (request.signal.aborted) break;
    request.onDelta(word);
    await new Promise((r) => setTimeout(r, 14));
  }
  request.onSentence(text);
  return { text, source: "offline:knowledge", firstTokenMs: 0, totalMs: performance.now() - started };
}

export function chat(kind: EngineKind, request: ChatRequest): Promise<ChatResult> {
  if (kind === "cloud") return cloudChat(request);
  if (kind === "desktop") return desktopChat(request);
  if (kind === "browser" && browserEngine) return browserChat(request);
  return offlineChat(request);
}
