"use client";

import Image from "next/image";
import Link from "next/link";
import { AnimatePresence, motion } from "motion/react";
import { ArrowLeft, ArrowUp, BookOpen, Cpu, Eye, Laptop, Loader2, Mic, Square, Volume2, VolumeX, X } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { GUIDES, worldBySlug, type GuideId } from "@/lib/content";
import { chat, hasCachedBrowserModel, loadBrowserModel, probeDesktop, type ChatResult, type EngineKind } from "@/lib/engine/engine";
import { browserRecognitionAvailable, listenInBrowser, Speaker, transcribeWithRuntime, WavRecorder } from "@/lib/engine/voice";
import type { Turn } from "@/lib/engine/knowledge";
import { useHydrated } from "@/lib/use-hydrated";
import { EnginePanel, engineLabel, type EngineState } from "./EnginePanel";

interface Message {
  id: string;
  role: "user" | "guide" | "note";
  guide?: GuideId;
  text: string;
  pending?: boolean;
  source?: string;
  ms?: number | null;
}

type Phase = "idle" | "thinking" | "streaming";
type Listening = false | "desktop" | "browser" | "transcribing";

const ENGINE_KEY = "lumen.engine";
const VOICE_KEY = "lumen.voice";
const uid = () => Math.random().toString(36).slice(2, 10);

/** Removes formatting a small model sometimes adds despite instructions. */
const clean = (text: string) =>
  text.replace(/\*\*?|__|`|#+\s/g, "").replace(/^\s*(?:[A-Z][a-z]+ ?){1,2}:\s+/, "").replace(/\s+([,.!?])/g, "$1").trim();

function postProgress(type: "visit" | "conversation" | "discovery", world: string, item = "") {
  void fetch("/api/progress", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ type, world, item }) }).catch(() => {});
}

type Props = { slug: string; visitorName: string; discovered: string[] };

function readSaved(key: string, guides: GuideId[]): { guide: GuideId; messages: Message[] } | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(key) ?? "null");
    if (!Array.isArray(saved?.messages) || !saved.messages.length) return null;
    return { guide: guides.includes(saved.guide) ? saved.guide : guides[0], messages: saved.messages.filter((m: Message) => !m.pending) };
  } catch {
    return null;
  }
}

/** Watches microphone level and calls done once the speaker pauses, or after a timeout. */
function watchSilence(rec: WavRecorder, active: () => boolean, done: (heard: boolean) => void) {
  const started = Date.now();
  let heard = false;
  let lastLoud = started;
  const timer = setInterval(() => {
    if (!active()) return clearInterval(timer);
    const now = Date.now();
    if (rec.level > 0.06) {
      heard = true;
      lastLoud = now;
    }
    if ((heard && now - lastLoud > 1300) || now - started > 15000 || (!heard && now - started > 7000)) {
      clearInterval(timer);
      done(heard);
    }
  }, 100);
}

export function WorldExperience(props: Props) {
  const hydrated = useHydrated();
  const world = worldBySlug(props.slug)!;
  if (hydrated) return <Experience {...props} />;
  const guide = GUIDES[world.guides[0]];
  return (
    <main className="relative isolate grid h-[calc(100svh-65px)] place-items-center overflow-hidden">
      <Image src={world.scene} alt="" fill priority sizes="100vw" className="-z-20 object-cover opacity-30 blur-[2px]" />
      <div className="absolute inset-0 -z-10 bg-gradient-to-br from-ink/80 via-ink/85 to-ink" />
      <div className="flex flex-col items-center gap-4">
        <span className="relative size-24 overflow-hidden rounded-full border border-white/15">
          <Image src={guide.portrait} alt="" fill priority sizes="96px" className="object-cover" />
        </span>
        <p className="text-sm text-paper/60">Entering {world.title}…</p>
      </div>
    </main>
  );
}

function Experience({ slug, visitorName, discovered }: Props) {
  const world = worldBySlug(slug)!;
  const storageKey = `lumen.chat.${world.id}`;
  const [saved] = useState(() => readSaved(storageKey, world.guides));
  const [guideId, setGuideId] = useState<GuideId>(saved?.guide ?? world.guides[0]);
  const guide = GUIDES[guideId];
  const [messages, setMessages] = useState<Message[]>(() => saved?.messages ?? [{ id: "greeting", role: "guide", guide: world.guides[0], text: GUIDES[world.guides[0]].greeting }]);
  const [phase, setPhase] = useState<Phase>("idle");
  const [speaking, setSpeaking] = useState(false);
  const [listening, setListening] = useState<Listening>(false);
  const [interim, setInterim] = useState("");
  const [input, setInput] = useState("");
  const [voiceOn, setVoiceOn] = useState(() => localStorage.getItem(VOICE_KEY) !== "off");
  const [found, setFound] = useState<string[]>(discovered);
  const [focus, setFocus] = useState<string | null>(null);
  const [notice, setNotice] = useState("");
  const [showEngine, setShowEngine] = useState(false);
  const [showExhibits, setShowExhibits] = useState(false);
  const [engine, setEngine] = useState<EngineState>({
    kind: "offline",
    desktop: { ok: false, checking: true },
    browser: { loading: false, progress: 0, text: "", ready: false },
  });

  const speaker = useRef<Speaker | null>(null);
  const recorder = useRef<WavRecorder | null>(null);
  const stopBrowserListening = useRef<(() => void) | null>(null);
  const abort = useRef<AbortController | null>(null);
  const halo = useRef<HTMLDivElement>(null);
  const scroller = useRef<HTMLDivElement>(null);
  const field = useRef<HTMLTextAreaElement>(null);
  const neural = useRef(false);

  /* ------------------------------------------------------------ setup -- */

  useEffect(() => {
    speaker.current = new Speaker(() => neural.current, setSpeaking);
    postProgress("visit", world.id);
    return () => {
      speaker.current?.stop();
      abort.current?.abort();
      stopBrowserListening.current?.();
    };
  }, [world.id]);

  useEffect(() => {
    if (phase === "idle") sessionStorage.setItem(storageKey, JSON.stringify({ guide: guideId, messages: messages.slice(-40) }));
  }, [messages, guideId, phase, storageKey]);

  const loadBrowser = useCallback(() => {
    setEngine((e) => ({ ...e, browser: { ...e.browser, loading: true, error: undefined } }));
    loadBrowserModel((progress, text) => setEngine((e) => ({ ...e, browser: { ...e.browser, progress, text } })))
      .then(() => {
        localStorage.setItem(ENGINE_KEY, "browser");
        setEngine((e) => ({ ...e, kind: "browser", browser: { loading: false, progress: 1, text: "Ready", ready: true } }));
      })
      .catch((error: Error) =>
        setEngine((e) => ({ ...e, browser: { loading: false, progress: 0, text: "", ready: false, error: error.message || "The model couldn't start on this device." } })),
      );
  }, []);

  const connectDesktop = useCallback(async (prefer: boolean) => {
    setEngine((e) => ({ ...e, desktop: { ...e.desktop, checking: true } }));
    const status = await probeDesktop();
    setEngine((e) => ({
      ...e,
      kind: status.ok && prefer ? "desktop" : e.kind === "desktop" && !status.ok ? "offline" : e.kind,
      desktop: { ok: status.ok, model: status.model, voice: status.voice, checking: false },
    }));
    return status.ok;
  }, []);

  useEffect(() => {
    const preference = localStorage.getItem(ENGINE_KEY);
    (async () => {
      const desktopOk = await connectDesktop(preference !== "browser" && preference !== "offline");
      if (preference === "offline") return;
      if ((!desktopOk || preference === "browser") && (await hasCachedBrowserModel())) loadBrowser();
    })();
  }, [connectDesktop, loadBrowser]);

  useEffect(() => {
    neural.current = engine.kind === "desktop" && Boolean(engine.desktop.voice);
  }, [engine.kind, engine.desktop.voice]);

  // Audio-reactive halo around the guide, driven outside React for smoothness.
  useEffect(() => {
    let frame = 0;
    let smooth = 0;
    const tick = () => {
      const level = Math.max(speaker.current?.level ?? 0, recorder.current?.level ?? 0);
      smooth += (level - smooth) * 0.25;
      halo.current?.style.setProperty("--level", smooth.toFixed(3));
      frame = requestAnimationFrame(tick);
    };
    tick();
    return () => cancelAnimationFrame(frame);
  }, []);

  useEffect(() => {
    scroller.current?.scrollTo({ top: scroller.current.scrollHeight, behavior: "smooth" });
  }, [messages, interim]);

  useEffect(() => {
    if (!notice) return;
    const t = setTimeout(() => setNotice(""), 4200);
    return () => clearTimeout(t);
  }, [notice]);

  /* ------------------------------------------------------------- talk -- */

  async function ask(raw: string, exhibit?: string) {
    const query = raw.trim();
    if (!query) return;
    abort.current?.abort();
    speaker.current?.stop();
    const controller = new AbortController();
    abort.current = controller;
    const replyId = uid();
    const speakingAs = guideId;
    const lower = query.toLowerCase();
    const mentioned = exhibit ?? world.exhibits.find((e) => lower.includes(e.name.toLowerCase().replace(/^the /, "")))?.name;
    const history: Turn[] = messages
      .filter((m) => (m.role === "user" || m.role === "guide") && m.text && !m.pending)
      .slice(-6)
      .map((m) => ({ role: m.role === "user" ? "user" : "assistant", content: m.text }));

    setMessages((m) => [...m, { id: uid(), role: "user", text: query }, { id: replyId, role: "guide", guide: speakingAs, text: "", pending: true }]);
    setInput("");
    setPhase("thinking");

    const patch = (fn: (m: Message) => Message) => setMessages((all) => all.map((m) => (m.id === replyId ? fn(m) : m)));
    const run = (kind: EngineKind) =>
      chat(kind, {
        world: world.id, guide: speakingAs, query, history, focus: mentioned ?? focus ?? undefined, visitorName, signal: controller.signal,
        onDelta: (text) => {
          setPhase("streaming");
          patch((m) => ({ ...m, text: m.text + text }));
        },
        onSentence: (sentence) => {
          if (voiceOn && !controller.signal.aborted) speaker.current?.say(clean(sentence), speakingAs);
        },
      });

    let result: ChatResult | null = null;
    try {
      result = await run(engine.kind);
    } catch (error) {
      if (controller.signal.aborted) return;
      if (engine.kind === "desktop") {
        setEngine((e) => ({ ...e, kind: "offline", desktop: { ...e.desktop, ok: false } }));
        setNotice("Lost the desktop runtime — answering from verified notes instead.");
      } else {
        setNotice((error as Error).message || "Something went wrong — answering from verified notes.");
      }
      patch((m) => ({ ...m, text: "" }));
      result = await run("offline").catch(() => null);
    }
    if (controller.signal.aborted) return;
    patch((m) => ({ ...m, pending: false, text: clean(result?.text || m.text) || "Sorry — I lost my train of thought. Could you ask that again?", source: result?.source, ms: result?.firstTokenMs }));
    setPhase("idle");
    postProgress("conversation", world.id);
    if (mentioned && !found.includes(mentioned)) {
      setFound((f) => [...f, mentioned]);
      postProgress("discovery", world.id, mentioned);
    }
  }

  function interrupt() {
    abort.current?.abort();
    speaker.current?.stop();
    setPhase("idle");
    setMessages((all) => all.map((m) => (m.pending ? { ...m, pending: false, text: m.text ? clean(m.text) : "(stopped)" } : m)));
  }

  function switchGuide(next: GuideId) {
    if (next === guideId) return;
    interrupt();
    setGuideId(next);
    setMessages((m) => [...m, { id: uid(), role: "note", text: `${GUIDES[next].name} joins the conversation` }, { id: uid(), role: "guide", guide: next, text: GUIDES[next].greeting }]);
  }

  function lookAt(name: string) {
    setFocus(name);
    setShowExhibits(false);
    void ask(world.id === "cafe" ? `Tell me about the ${name}.` : `Tell me about ${name.replace(/^The /, "the ")}.`, name);
  }

  function toggleVoice() {
    const next = !voiceOn;
    setVoiceOn(next);
    localStorage.setItem(VOICE_KEY, next ? "on" : "off");
    if (!next) speaker.current?.stop();
  }

  function replay(message: Message) {
    speaker.current?.stop();
    speaker.current?.say(message.text, message.guide ?? guideId);
  }

  /* ----------------------------------------------------------- listen -- */

  async function startListening() {
    interrupt();
    if (engine.desktop.ok) {
      const rec = new WavRecorder();
      try {
        await rec.start();
      } catch {
        setNotice("Microphone access was blocked. Allow it in your browser's site settings.");
        return;
      }
      recorder.current = rec;
      setListening("desktop");
      watchSilence(rec, () => recorder.current === rec, (heard) => void finishListening(heard));
    } else if (browserRecognitionAvailable()) {
      let finalText = "";
      setListening("browser");
      setInterim("");
      stopBrowserListening.current = listenInBrowser(
        (text, final) => {
          setInterim(text);
          if (final) finalText = text;
        },
        (error) => {
          stopBrowserListening.current = null;
          setListening(false);
          setInterim("");
          if (error) setNotice(error);
          else if (finalText.trim()) void ask(finalText);
        },
      );
    } else {
      setNotice("Voice input needs the Lumen desktop runtime or a browser with speech recognition, such as Chrome or Edge.");
    }
  }

  async function finishListening(heard = true) {
    if (listening === "browser" || stopBrowserListening.current) {
      stopBrowserListening.current?.();
      return;
    }
    const rec = recorder.current;
    recorder.current = null;
    if (!rec) return;
    const wav = await rec.stop();
    if (!heard) {
      setListening(false);
      setNotice("I didn't hear anything — try again.");
      return;
    }
    setListening("transcribing");
    try {
      const text = await transcribeWithRuntime(wav);
      setListening(false);
      if (text) void ask(text);
      else setNotice("I didn't catch that — could you say it again?");
    } catch (error) {
      setListening(false);
      setNotice((error as Error).message);
    }
  }

  /* ----------------------------------------------------------- render -- */

  const label = engineLabel(engine);
  const status = listening === "transcribing" ? "Understanding…" : listening ? "Listening…" : phase === "thinking" ? "Thinking…" : speaking ? "Speaking" : phase === "streaming" ? "Answering" : "Ready to talk";
  const busy = phase !== "idle";
  const showSuggestions = !busy && messages.filter((m) => m.role === "user").length < 2;
  const EngineIcon = engine.kind === "desktop" ? Laptop : engine.kind === "browser" ? Cpu : BookOpen;

  const exhibitList = (
    <ul className="space-y-1.5">
      {world.exhibits.map((exhibit) => {
        const seen = found.includes(exhibit.name);
        return (
          <li key={exhibit.name}>
            <button
              onClick={() => lookAt(exhibit.name)}
              className={`group flex w-full items-start gap-3 rounded-xl border px-3.5 py-2.5 text-left transition ${focus === exhibit.name ? "border-white/25 bg-white/[0.07]" : "border-transparent hover:border-line hover:bg-white/[0.04]"}`}
            >
              <span className="mt-1.5 size-2 shrink-0 rounded-full transition" style={{ background: seen ? world.accent : "rgb(255 255 255 / 0.18)", boxShadow: seen ? `0 0 10px ${world.accent}` : undefined }} />
              <span className="min-w-0">
                <span className="block text-sm font-medium">{exhibit.name}</span>
                <span className="mt-0.5 line-clamp-2 block text-xs leading-relaxed text-paper/50">{exhibit.detail}</span>
              </span>
              <Eye className="ml-auto mt-0.5 size-3.5 shrink-0 text-paper/30 opacity-0 transition group-hover:opacity-100" />
            </button>
          </li>
        );
      })}
    </ul>
  );

  return (
    <main className="relative isolate h-[calc(100svh-65px)] overflow-hidden" style={{ ["--accent" as string]: world.accent }}>
      <div className="absolute inset-0 -z-20">
        <Image src={world.scene} alt="" fill priority sizes="100vw" className="kenburns object-cover opacity-30 blur-[2px]" />
        <div className="absolute inset-0 bg-gradient-to-br from-ink/80 via-ink/85 to-ink" />
        <div className="absolute -left-32 top-1/4 size-[520px] rounded-full blur-[140px]" style={{ background: `${world.accent}22` }} />
      </div>

      <div className="mx-auto grid h-full max-w-7xl gap-6 px-4 py-4 sm:px-6 lg:grid-cols-[minmax(0,0.85fr)_minmax(0,1.15fr)] lg:py-6">
        {/* ------------------------------------------------ guide stage -- */}
        <section className="hidden min-h-0 flex-col lg:flex">
          <Link href="/app" className="inline-flex w-fit items-center gap-1.5 text-sm text-paper/55 transition hover:text-paper"><ArrowLeft className="size-4" /> All worlds</Link>
          <div className="mt-4 flex items-baseline gap-3">
            <p className="text-xs font-semibold uppercase tracking-[0.2em]" style={{ color: world.accent }}>{world.kicker}</p>
            <h1 className="display text-2xl font-light">{world.title}</h1>
          </div>

          <div className="relative mt-6 flex flex-1 flex-col items-center justify-center">
            <div ref={halo} className="relative aspect-[4/5] w-full max-w-[19rem]" style={{ ["--level" as string]: 0 }}>
              <div className="absolute -inset-6 rounded-[46%] opacity-[calc(0.35+var(--level)*0.65)] blur-2xl transition-opacity" style={{ background: `radial-gradient(circle, ${world.accent}66, transparent 70%)`, transform: "scale(calc(1 + var(--level) * 0.12))" }} />
              {(speaking || listening) && <div className="ring-pulse absolute -inset-2 rounded-t-full rounded-b-[2rem] border-2" style={{ borderColor: listening ? "#7cb8f2" : world.accent }} />}
              <AnimatePresence mode="wait">
                <motion.div key={guideId} initial={{ opacity: 0, scale: 0.96, filter: "blur(8px)" }} animate={{ opacity: 1, scale: 1, filter: "blur(0px)" }} exit={{ opacity: 0, scale: 1.02, filter: "blur(8px)" }} transition={{ duration: 0.5, ease: [0.22, 1, 0.36, 1] }} className="absolute inset-0 overflow-hidden rounded-t-full rounded-b-[2rem] border border-white/15 shadow-2xl shadow-black/60">
                  <Image src={guide.portrait} alt={`${guide.name}, ${guide.role}`} fill priority sizes="320px" className="object-cover" style={{ transform: "scale(calc(1.02 + var(--level) * 0.015))" }} />
                  <div className="absolute inset-x-0 bottom-0 h-1/3 bg-gradient-to-t from-ink/90 to-transparent" />
                </motion.div>
              </AnimatePresence>
              <div className="absolute inset-x-0 bottom-5 text-center">
                <p className="display text-3xl font-light">{guide.name}</p>
                <p className="text-sm text-paper/60">{guide.role}</p>
              </div>
            </div>

            <div className="mt-5 inline-flex items-center gap-2 rounded-full border border-line bg-black/30 px-4 py-1.5 text-xs text-paper/75 backdrop-blur">
              <span className={`size-1.5 rounded-full ${busy || speaking || listening ? "animate-pulse" : ""}`} style={{ background: listening ? "#7cb8f2" : busy || speaking ? world.accent : "#6fd3a0" }} />
              {status}
            </div>

            {world.guides.length > 1 && (
              <div className="mt-4 flex gap-2 rounded-full border border-line bg-black/30 p-1 backdrop-blur" role="tablist" aria-label="Choose a guide">
                {world.guides.map((g) => (
                  <button key={g} role="tab" aria-selected={g === guideId} onClick={() => switchGuide(g)} className={`flex items-center gap-2 rounded-full py-1 pl-1 pr-3.5 text-sm transition ${g === guideId ? "bg-white/12 text-paper" : "text-paper/55 hover:text-paper"}`}>
                    <span className="relative size-7 overflow-hidden rounded-full"><Image src={GUIDES[g].portrait} alt="" fill sizes="28px" className="object-cover" /></span>
                    {GUIDES[g].name}
                  </button>
                ))}
              </div>
            )}
          </div>

          <div className="glass mt-5 max-h-[34%] min-h-0 overflow-hidden rounded-2xl">
            <div className="flex items-center justify-between px-4 pt-3.5 pb-2">
              <p className="text-xs font-semibold uppercase tracking-[0.18em] text-paper/55">Look closer · {world.exhibitLabel}</p>
              <p className="text-xs text-paper/45">{world.exhibits.filter((e) => found.includes(e.name)).length}/{world.exhibits.length} explored</p>
            </div>
            <div className="scrollbar-thin max-h-[calc(100%-2.5rem)] overflow-y-auto px-1.5 pb-2">{exhibitList}</div>
          </div>
        </section>

        {/* ------------------------------------------------ conversation -- */}
        <section className="glass relative flex min-h-0 flex-col overflow-hidden rounded-3xl">
          <header className="flex items-center gap-3 border-b border-line px-4 py-3 sm:px-5">
            <Link href="/app" className="rounded-full p-1.5 text-paper/60 hover:bg-white/5 lg:hidden" aria-label="All worlds"><ArrowLeft className="size-5" /></Link>
            <div className="relative size-10 shrink-0 overflow-hidden rounded-full border border-white/15 lg:hidden">
              <Image src={guide.portrait} alt="" fill sizes="40px" className="object-cover" />
            </div>
            <div className="min-w-0 lg:hidden">
              <p className="truncate font-semibold">{guide.name}</p>
              <p className="truncate text-xs text-paper/55">{status}</p>
            </div>
            <button onClick={() => setShowEngine(true)} className="hidden items-center gap-2.5 rounded-full border border-line bg-white/[0.03] py-1.5 pl-2 pr-3.5 text-left transition hover:bg-white/[0.07] lg:flex">
              <span className="grid size-7 place-items-center rounded-full bg-white/5 text-glow">{engine.desktop.checking || engine.browser.loading ? <Loader2 className="size-3.5 animate-spin" /> : <EngineIcon className="size-3.5" />}</span>
              <span>
                <span className="block text-xs font-semibold">{label.title}</span>
                <span className="block max-w-[16rem] truncate text-[11px] text-paper/50">{engine.browser.loading ? `Downloading model · ${Math.round(engine.browser.progress * 100)}%` : label.detail}</span>
              </span>
            </button>
            <div className="ml-auto flex items-center gap-1">
              <button onClick={() => setShowExhibits(true)} className="rounded-full p-2 text-paper/65 hover:bg-white/5 lg:hidden" aria-label={world.exhibitLabel}><Eye className="size-5" /></button>
              <button onClick={() => setShowEngine(true)} className="rounded-full p-2 text-paper/65 hover:bg-white/5 lg:hidden" aria-label="AI engine"><EngineIcon className="size-5" /></button>
              <button onClick={toggleVoice} className="rounded-full p-2 text-paper/65 transition hover:bg-white/5 hover:text-paper" aria-label={voiceOn ? "Mute voice" : "Turn voice on"} title={voiceOn ? "Mute voice" : "Turn voice on"}>
                {voiceOn ? <Volume2 className="size-5" /> : <VolumeX className="size-5" />}
              </button>
            </div>
          </header>

          {engine.kind === "offline" && !engine.desktop.checking && !engine.browser.loading && (
            <button onClick={() => setShowEngine(true)} className="mx-4 mt-3 rounded-xl border border-glow/25 bg-glow/[0.06] px-4 py-2.5 text-left text-xs text-paper/75 transition hover:bg-glow/10 sm:mx-5">
              <span className="font-semibold text-glow">Knowledge mode.</span> Answers come from verified notes. Enable on-device AI or connect the desktop runtime for open conversation →
            </button>
          )}
          {engine.browser.loading && (
            <div className="mx-4 mt-3 sm:mx-5">
              <div className="h-1 overflow-hidden rounded-full bg-white/10"><div className="h-full rounded-full transition-all" style={{ width: `${Math.round(engine.browser.progress * 100)}%`, background: world.accent }} /></div>
              <p className="mt-1.5 truncate text-[11px] text-paper/45">Preparing on-device AI · {engine.browser.text}</p>
            </div>
          )}

          <div ref={scroller} className="scrollbar-thin flex-1 space-y-5 overflow-y-auto px-4 py-6 sm:px-6" aria-live="polite">
            {messages.length <= 2 && (
              <div className="flex flex-col items-center pb-2 text-center lg:hidden">
                <div className="relative aspect-[4/5] w-40 overflow-hidden rounded-t-full rounded-b-3xl border border-white/15 shadow-2xl shadow-black/50">
                  <Image src={guide.portrait} alt={`${guide.name}, ${guide.role}`} fill sizes="160px" className="object-cover" />
                </div>
                <p className="display mt-3 text-2xl font-light">{guide.name}</p>
                <p className="text-sm text-paper/55">{guide.role} · {world.title}</p>
              </div>
            )}
            <AnimatePresence initial={false}>
              {messages.map((m) =>
                m.role === "note" ? (
                  <motion.p key={m.id} initial={{ opacity: 0 }} animate={{ opacity: 1 }} className="text-center text-xs uppercase tracking-[0.18em] text-paper/40">{m.text}</motion.p>
                ) : m.role === "user" ? (
                  <motion.div key={m.id} initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} className="flex justify-end">
                    <p className="max-w-[85%] whitespace-pre-wrap rounded-2xl rounded-br-md bg-paper px-4 py-2.5 text-[15px] leading-relaxed text-ink">{m.text}</p>
                  </motion.div>
                ) : (
                  <motion.div key={m.id} initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.35 }} className="group flex items-end gap-3">
                    <span className="relative size-8 shrink-0 overflow-hidden rounded-full border border-white/15">
                      <Image src={GUIDES[m.guide ?? guideId].portrait} alt="" fill sizes="32px" className="object-cover" />
                    </span>
                    <div className="max-w-[85%]">
                      <div className="rounded-2xl rounded-bl-md border border-line bg-white/[0.05] px-4 py-2.5 text-[15px] leading-relaxed">
                        {m.text ? (
                          <p className="whitespace-pre-wrap">{m.text}{m.pending && <span className="ml-0.5 inline-block h-4 w-0.5 translate-y-0.5 animate-pulse" style={{ background: world.accent }} />}</p>
                        ) : (
                          <span className="typing flex gap-1 py-1.5" aria-label={`${GUIDES[m.guide ?? guideId].name} is thinking`}>
                            <span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" />
                          </span>
                        )}
                      </div>
                      {!m.pending && m.text && (
                        <div className="mt-1 flex items-center gap-2 pl-1 text-[11px] text-paper/35 opacity-0 transition group-hover:opacity-100">
                          <span>{GUIDES[m.guide ?? guideId].name}</span>
                          {m.ms != null && m.ms > 0 && <span>· first words in {(m.ms / 1000).toFixed(1)}s</span>}
                          <button onClick={() => replay(m)} className="inline-flex items-center gap-1 rounded px-1 hover:text-paper/70" aria-label="Play this answer aloud"><Volume2 className="size-3" /> Play</button>
                        </div>
                      )}
                    </div>
                  </motion.div>
                ),
              )}
            </AnimatePresence>
            {interim && <p className="text-right text-[15px] italic text-paper/50">{interim}…</p>}
          </div>

          {showSuggestions && (
            <div className="scrollbar-thin flex gap-2 overflow-x-auto px-4 pb-3 sm:px-6">
              {world.suggestions.filter((s) => !messages.some((m) => m.role === "user" && m.text === s)).map((s) => (
                <button key={s} onClick={() => void ask(s)} className="shrink-0 rounded-full border border-line bg-white/[0.03] px-3.5 py-1.5 text-sm text-paper/75 transition hover:border-white/20 hover:bg-white/[0.07] hover:text-paper">{s}</button>
              ))}
            </div>
          )}

          <form
            onSubmit={(e) => {
              e.preventDefault();
              void ask(input);
            }}
            className="border-t border-line p-3 sm:p-4"
          >
            <div className="flex items-end gap-2 rounded-2xl border border-line bg-black/25 p-1.5 transition focus-within:border-white/25">
              <button
                type="button"
                onClick={() => (listening ? void finishListening() : void startListening())}
                disabled={listening === "transcribing"}
                className={`relative grid size-10 shrink-0 place-items-center rounded-xl transition ${listening ? "bg-[#7cb8f2] text-ink" : "text-paper/70 hover:bg-white/5 hover:text-paper"}`}
                aria-label={listening ? "Stop listening" : "Speak to your guide"}
                title={listening ? "Stop listening" : "Speak"}
              >
                {listening === "transcribing" ? <Loader2 className="size-5 animate-spin" /> : listening ? <Square className="size-4 fill-current" /> : <Mic className="size-5" />}
                {listening && listening !== "transcribing" && <span className="ring-pulse absolute inset-0 rounded-xl border-2 border-[#7cb8f2]" />}
              </button>
              <textarea
                ref={field}
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === "Enter" && !e.shiftKey) {
                    e.preventDefault();
                    void ask(input);
                  }
                }}
                rows={1}
                maxLength={500}
                placeholder={listening ? "Listening…" : `Ask ${guide.name.replace("Professor ", "")} anything…`}
                className="max-h-32 min-h-10 flex-1 resize-none bg-transparent px-1 py-2.5 text-[15px] outline-none placeholder:text-paper/35 focus-visible:outline-none [field-sizing:content]"
                aria-label={`Message ${guide.name}`}
              />
              {busy || speaking ? (
                <button type="button" onClick={interrupt} className="grid size-10 shrink-0 place-items-center rounded-xl bg-white/10 text-paper transition hover:bg-white/15" aria-label="Stop">
                  <Square className="size-4 fill-current" />
                </button>
              ) : (
                <button type="submit" disabled={!input.trim()} className="grid size-10 shrink-0 place-items-center rounded-xl bg-paper text-ink transition hover:bg-white disabled:opacity-30" aria-label="Send">
                  <ArrowUp className="size-5" />
                </button>
              )}
            </div>
            <p className="mt-2 px-1 text-center text-[11px] text-paper/35">
              {guide.name} is a fictional AI guide and can make mistakes. Conversations are processed on your device.
            </p>
          </form>
        </section>
      </div>

      <AnimatePresence>
        {notice && (
          <motion.div initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: 16 }} className="glass fixed bottom-6 left-1/2 z-[80] -translate-x-1/2 rounded-full px-5 py-2.5 text-sm shadow-2xl" role="status">
            {notice}
          </motion.div>
        )}
        {showExhibits && (
          <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} className="fixed inset-0 z-[70] bg-black/60 backdrop-blur-sm lg:hidden" onClick={() => setShowExhibits(false)}>
            <motion.div initial={{ y: "100%" }} animate={{ y: 0 }} exit={{ y: "100%" }} transition={{ type: "spring", damping: 30, stiffness: 300 }} onClick={(e) => e.stopPropagation()} className="glass absolute inset-x-0 bottom-0 max-h-[75svh] overflow-y-auto rounded-t-3xl p-4">
              <div className="mb-3 flex items-center justify-between px-2">
                <p className="font-semibold">{world.exhibitLabel}</p>
                <button onClick={() => setShowExhibits(false)} className="rounded-full p-1.5 hover:bg-white/10" aria-label="Close"><X className="size-5" /></button>
              </div>
              {world.guides.length > 1 && (
                <div className="mb-3 flex gap-2 px-2">
                  {world.guides.map((g) => (
                    <button key={g} onClick={() => { switchGuide(g); setShowExhibits(false); }} className={`rounded-full px-3.5 py-1.5 text-sm ${g === guideId ? "bg-white/15" : "bg-white/5 text-paper/60"}`}>Talk to {GUIDES[g].name}</button>
                  ))}
                </div>
              )}
              {exhibitList}
            </motion.div>
          </motion.div>
        )}
        {showEngine && (
          <EnginePanel
            state={engine}
            onClose={() => setShowEngine(false)}
            onSelect={(kind) => {
              localStorage.setItem(ENGINE_KEY, kind);
              setEngine((e) => ({ ...e, kind }));
              setShowEngine(false);
            }}
            onRetryDesktop={() => void connectDesktop(true).then((ok) => ok && localStorage.setItem(ENGINE_KEY, "desktop"))}
            onLoadBrowser={loadBrowser}
          />
        )}
      </AnimatePresence>
    </main>
  );
}
