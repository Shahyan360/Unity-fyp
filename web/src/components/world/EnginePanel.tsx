"use client";

import { motion } from "motion/react";
import { BookOpen, Check, Cpu, Laptop, Loader2, MonitorDown, RefreshCw, Sparkles, X } from "lucide-react";
import { useEffect, useState } from "react";
import { BROWSER_MODELS, browserModelChoice, runtimeUrl, setBrowserModelChoice, setRuntimeUrl, webGpuSupport, type EngineKind } from "@/lib/engine/engine";
import Link from "next/link";

export interface EngineState {
  kind: EngineKind;
  cloud: { ok: boolean; model?: string; checking: boolean };
  desktop: { ok: boolean; model?: string; voice?: string; checking: boolean };
  browser: { loading: boolean; progress: number; text: string; ready: boolean; error?: string };
}

/** Where answers come from when the current engine drops out. */
export function fallbackKind(state: EngineState): EngineKind {
  if (state.cloud.ok) return "cloud";
  if (state.browser.ready) return "browser";
  return "offline";
}

const modelName = (id?: string) =>
  ({
    "gemma-4-26b-a4b-it": "Gemma 4 · 26B", "gemma-4-31b-it": "Gemma 4 · 31B", "google/gemma-4-31b-it": "Gemma 4 · 31B",
    "meta/llama-3.3-70b": "Llama 3.3 · 70B", "openai/gpt-oss-120b": "gpt-oss · 120B",
  })[id ?? ""] ?? "Open model";

export function engineLabel(state: EngineState) {
  if (state.kind === "cloud") return { title: "Live AI", detail: state.cloud.checking ? "Connecting…" : `${modelName(state.cloud.model)} · instant, nothing to install` };
  if (state.kind === "desktop") return { title: "Lumen desktop runtime", detail: `${state.desktop.model ?? "Local model"} · ${state.desktop.voice === "kokoro" ? "studio voices" : "neural voices"}` };
  if (state.kind === "browser") return { title: "On-device AI", detail: "Qwen 3.5 in your browser (WebGPU)" };
  return { title: "Offline knowledge", detail: "Verified notes, no generation" };
}

export function EnginePanel({ state, onClose, onSelect, onRetryDesktop, onLoadBrowser }: {
  state: EngineState;
  onClose: () => void;
  onSelect: (kind: EngineKind) => void;
  onRetryDesktop: () => void;
  onLoadBrowser: () => void;
}) {
  const [gpu, setGpu] = useState<{ supported: boolean; reason?: string } | null>(null);
  const [url, setUrl] = useState(runtimeUrl);
  const [model, setModel] = useState<string>(browserModelChoice);
  useEffect(() => {
    void webGpuSupport().then(setGpu);
  }, []);

  const option = (kind: EngineKind, icon: React.ReactNode, title: string, body: React.ReactNode, available: boolean, extra?: React.ReactNode) => (
    <div className={`rounded-2xl border p-4 transition ${state.kind === kind ? "border-glow/50 bg-glow/[0.06]" : "border-line bg-white/[0.02]"}`}>
      <div className="flex items-start gap-3">
        <span className="mt-0.5 grid size-9 shrink-0 place-items-center rounded-xl bg-white/5 text-glow">{icon}</span>
        <div className="min-w-0 flex-1">
          <div className="flex items-center justify-between gap-3">
            <p className="font-semibold">{title}</p>
            {state.kind === kind ? (
              <span className="inline-flex items-center gap-1 text-xs text-glow"><Check className="size-3.5" /> In use</span>
            ) : available ? (
              <button onClick={() => onSelect(kind)} className="rounded-full bg-white/10 px-3 py-1 text-xs font-medium hover:bg-white/15">Use this</button>
            ) : null}
          </div>
          <div className="mt-1 text-sm leading-relaxed text-paper/60">{body}</div>
          {extra}
        </div>
      </div>
    </div>
  );

  return (
    <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} className="fixed inset-0 z-[70] grid place-items-center bg-black/60 p-4 backdrop-blur-sm" onClick={onClose}>
      <motion.div initial={{ y: 20, scale: 0.98 }} animate={{ y: 0, scale: 1 }} onClick={(e) => e.stopPropagation()} className="glass w-full max-w-xl rounded-3xl p-6 shadow-2xl" role="dialog" aria-label="Choose how answers are generated">
        <div className="flex items-start justify-between">
          <div>
            <h2 className="display text-2xl font-light">How your guide thinks</h2>
            <p className="mt-1 text-sm text-paper/60">Live AI works instantly in any browser. Prefer full privacy? Run an open model on this device instead.</p>
          </div>
          <button onClick={onClose} className="rounded-full p-2 hover:bg-white/10" aria-label="Close"><X className="size-5" /></button>
        </div>
        <div className="mt-6 space-y-3">
          {option("cloud", <Sparkles className="size-4.5" />, "Live AI",
            state.cloud.checking ? <>Connecting…</> : state.cloud.ok
              ? <>{modelName(state.cloud.model)}, an open-weight model on Google&apos;s free Gemini API. Answers start within a few seconds on any device — nothing to download. Grounded in each world&apos;s verified notes, which also answer when the free service is busy.</>
              : <>The hosted model isn&apos;t reachable right now. Verified notes and on-device AI still work.</>,
            state.cloud.ok)}
          {option("desktop", <Laptop className="size-4.5" />, "Lumen desktop runtime",
            state.desktop.ok ? <>Connected · {state.desktop.model}. Natural studio voices and local speech recognition.</> :
              <>Run Lumen&apos;s local runtime on this computer for the fastest answers and the guides&apos; own voices. <Link href="/download" className="underline">Get it</Link>.</>,
            state.desktop.ok,
            <div className="mt-3 flex gap-2">
              <input value={url} onChange={(e) => setUrl(e.target.value)} className="min-w-0 flex-1 rounded-xl border border-line bg-black/20 px-3 py-2 text-xs" aria-label="Runtime address" />
              <button onClick={() => { setRuntimeUrl(url); onRetryDesktop(); }} className="inline-flex items-center gap-1.5 rounded-xl bg-white/10 px-3 py-2 text-xs hover:bg-white/15">
                {state.desktop.checking ? <Loader2 className="size-3.5 animate-spin" /> : <RefreshCw className="size-3.5" />} Connect
              </button>
            </div>)}
          {option("browser", <Cpu className="size-4.5" />, "On-device AI in this browser",
            gpu && !gpu.supported ? gpu.reason : <>Private mode: downloads an open model once (0.7–1.6 GB), then runs on your graphics card — even offline.</>,
            state.browser.ready,
            gpu?.supported ? (
              <div className="mt-3 space-y-2">
                {!state.browser.ready && !state.browser.loading && (
                  <>
                    <div className="grid gap-2 sm:grid-cols-2">
                      {BROWSER_MODELS.map((m) => (
                        <button key={m.id} onClick={() => { setModel(m.id); setBrowserModelChoice(m.id); }} className={`rounded-xl border p-3 text-left text-xs ${model === m.id ? "border-glow/50 bg-glow/[0.06]" : "border-line"}`}>
                          <span className="block font-semibold text-paper">{m.label} <span className="font-normal text-mute">· {m.size}</span></span>
                          <span className="mt-1 block text-paper/55">{m.note}</span>
                        </button>
                      ))}
                    </div>
                    <button onClick={onLoadBrowser} className="inline-flex items-center gap-2 rounded-xl bg-paper px-4 py-2.5 text-sm font-semibold text-ink"><MonitorDown className="size-4" /> Download and enable</button>
                  </>
                )}
                {state.browser.loading && (
                  <div>
                    <div className="h-2 overflow-hidden rounded-full bg-white/10"><div className="h-full rounded-full bg-gradient-to-r from-glow to-[#f2a65a] transition-all" style={{ width: `${Math.round(state.browser.progress * 100)}%` }} /></div>
                    <p className="mt-2 truncate text-xs text-mute">{Math.round(state.browser.progress * 100)}% · {state.browser.text}</p>
                  </div>
                )}
                {state.browser.error && <p className="text-xs text-[#ffc2b8]">{state.browser.error}</p>}
              </div>
            ) : null)}
          {option("offline", <BookOpen className="size-4.5" />, "Offline knowledge",
            <>Instant answers from each world&apos;s verified notes. Works everywhere, but can&apos;t hold an open conversation.</>, true)}
        </div>
      </motion.div>
    </motion.div>
  );
}
