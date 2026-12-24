"use client";

import Image from "next/image";
import Link from "next/link";
import { AnimatePresence, motion } from "motion/react";
import { ArrowLeft, ArrowUp, BookOpen, Cpu, Eye, Footprints, Laptop, Loader2, MessageCircle, Mic, Sparkles, Square, UserRound, Volume2, VolumeX, X } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { GUIDES, worldBySlug, type GuideId } from "@/lib/content";
import { chat, loadBrowserModel, probeCloud, probeDesktop, type ChatResult, type EngineKind } from "@/lib/engine/engine";
import { browserRecognitionAvailable, listenInBrowser, Speaker, transcribeWithRuntime, WavRecorder } from "@/lib/engine/voice";
import { loadKokoro, onKokoro, kokoroState } from "@/lib/engine/kokoro";
import type { Turn } from "@/lib/engine/knowledge";
import { useHydrated } from "@/lib/use-hydrated";
import { GuideAvatar } from "@/components/guide/GuideAvatar";
import { preloadAvatar } from "@/components/guide/avatar-scene";
import { EnginePanel, engineLabel, fallbackKind, type EngineState } from "./EnginePanel";
import { LiveWorld } from "./LiveWorld";
import { WORLDS_3D } from "@/lib/worlds3d";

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
const EASE = [0.22, 1, 0.36, 1] as const;

/** Removes formatting a small model sometimes adds despite instructions. */
const clean = (text: string) =>
  text.replace(/\*\*?|__|`|#+\s/g, "").replace(/^\s*(?:[A-Z][a-z]+ ?){1,2}:\s+/, "").replace(/\s+([,.!?])/g, "$1").trim();

/** Splits text into sentences so speech can start after the first one. */
export const sentences = (text: string) => text.match(/[^.!?]+[.!?]+\S*\s*|[^.!?]+$/g)?.map((s) => s.trim()).filter(Boolean) ?? [text];

function postProgress(type: "visit" | "conversation" | "discovery", world: string, item = "") {
  void fetch("/api/progress", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ type, world, item }) }).catch(() => {});
}

type Props = { slug: string; visitorName: string; signedIn: boolean; discovered: string[] };

function readSaved(key: string, guides: GuideId[]): { guide: GuideId; messages: Message[] } | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(key) ?? "null");
    if (!Array.isArray(saved?.messages) || !saved.messages.length) return null;
    return { guide: guides.includes(saved.guide) ? saved.guide : guides[0], messages: saved.messages.filter((m: Message) => !m.pending) };
  } catch {
    return null;
  }
}

const foundKey = (world: string) => `lumen.found.${world}`;
function readFound(world: string, discovered: string[]) {
  try {
    const local = JSON.parse(localStorage.getItem(foundKey(world)) ?? "[]");
    return [...new Set([...discovered, ...(Array.isArray(local) ? local : [])])];
  } catch {
    return discovered;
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
  return (
    <main className="relative isolate grid h-svh place-items-center overflow-hidden">
      <Image src={world.scene} alt="" fill priority sizes="100vw" className="-z-20 object-cover opacity-40" />
      <div className="absolute inset-0 -z-10 bg-ink/70" />
      <div className="text-center">
        <p className="text-xs font-semibold uppercase tracking-[0.3em]" style={{ color: world.accent }}>{world.kicker}</p>
        <p className="display mt-2 text-5xl font-light">{world.title}</p>
      </div>
    </main>
  );
}

function Experience({ slug, visitorName, signedIn, discovered }: Props) {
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
  const [found, setFound] = useState<string[]>(() => readFound(world.id, discovered));
  const [focus, setFocus] = useState<string | null>(null);
  const [notice, setNotice] = useState("");
  const [showEngine, setShowEngine] = useState(false);
  const [showExhibits, setShowExhibits] = useState(false);
  const [exploring, setExploring] = useState(false);
  const [worldLive, setWorldLive] = useState(false);
  const hasWorld = Boolean(WORLDS_3D[world.id]);
  const [voices, setVoices] = useState(() => ({ state: kokoroState(), progress: 0 }));
  const [engine, setEngine] = useState<EngineState>({
    kind: "cloud",
    cloud: { ok: false, checking: true },
    desktop: { ok: false, checking: false },
    browser: { loading: false, progress: 0, text: "", ready: false },
  });

  const speaker = useRef<Speaker | null>(null);
  const recorder = useRef<WavRecorder | null>(null);
  const stopBrowserListening = useRef<(() => void) | null>(null);
  const abort = useRef<AbortController | null>(null);
  const scroller = useRef<HTMLDivElement>(null);
  const engineKind = useRef<EngineKind>("cloud");
  const desktopVoice = useRef(false);

  /* ------------------------------------------------------------ setup -- */

  useEffect(() => {
    speaker.current = new Speaker(() => (engineKind.current === "desktop" && desktopVoice.current ? "desktop" : "kokoro"), setSpeaking);
    if (signedIn) postProgress("visit", world.id);
    world.guides.forEach((g) => preloadAvatar(`/guides/${g}.glb`));
    const off = onKokoro((state, progress) => setVoices({ state, progress }));
    // Load neural voices once the scene has settled, so the guide appears first.
    const warm = setTimeout(() => void loadKokoro(), 2500);
    return () => {
      clearTimeout(warm);
      off();
      speaker.current?.stop();
      abort.current?.abort();
      stopBrowserListening.current?.();
    };
  }, [world.id, world.guides, signedIn]);

  useEffect(() => {
    if (phase === "idle") sessionStorage.setItem(storageKey, JSON.stringify({ guide: guideId, messages: messages.slice(-40) }));
  }, [messages, guideId, phase, storageKey]);

  useEffect(() => {
    engineKind.current = engine.kind;
    desktopVoice.current = Boolean(engine.desktop.voice);
  }, [engine.kind, engine.desktop.voice]);

  const loadBrowser = useCallback(() => {
    setEngine((e) => ({ ...e, browser: { ...e.browser, loading: true, error: undefined } }));
    loadBrowserModel((progress, text) => setEngine((e) => ({ ...e, browser: { ...e.browser, progress, text } })))
      .then(() => {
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
      kind: status.ok && prefer ? "desktop" : e.kind === "desktop" && !status.ok ? fallbackKind(e) : e.kind,
      desktop: { ok: status.ok, model: status.model, voice: status.voice, checking: false },
    }));
    return status.ok;
  }, []);

  // The hosted model answers by default, with nothing to download. On-device
  // AI and the desktop runtime are opt-in, remembered per browser.
  useEffect(() => {
    const preference = localStorage.getItem(ENGINE_KEY);
    (async () => {
      const status = await probeCloud();
      setEngine((e) => ({
        ...e,
        cloud: { ok: status.ok, model: status.model, checking: false },
        kind: preference === "offline" ? "offline" : e.kind === "cloud" && !status.ok ? fallbackKind({ ...e, cloud: { ok: false, checking: false } }) : e.kind,
      }));
      if (preference === "desktop") await connectDesktop(true);
      else if (preference === "browser") loadBrowser();
    })();
  }, [connectDesktop, loadBrowser]);

  useEffect(() => {
    scroller.current?.scrollTo({ top: scroller.current.scrollHeight, behavior: "smooth" });
  }, [messages, interim]);

  useEffect(() => {
    if (!notice) return;
    const t = setTimeout(() => setNotice(""), 4200);
    return () => clearTimeout(t);
  }, [notice]);

  const level = useCallback(() => speaker.current?.level ?? 0, []);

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
        world: world.id, guide: speakingAs, query, history, focus: mentioned ?? focus ?? undefined, visitorName: visitorName || undefined, signal: controller.signal,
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
        setEngine((e) => ({ ...e, desktop: { ...e.desktop, ok: false }, kind: fallbackKind({ ...e, desktop: { ...e.desktop, ok: false } }) }));
        setNotice("Lost the desktop runtime — continuing online.");
      } else if (engine.kind === "cloud" && engine.browser.ready) {
        setNotice("The online guide is busy — answering on this device.");
        patch((m) => ({ ...m, text: "" }));
        result = await run("browser").catch(() => null);
      } else {
        setNotice((error as Error).message || "Something went wrong — answering from verified notes.");
      }
      if (!result) {
        patch((m) => ({ ...m, text: "" }));
        result = await run("offline").catch(() => null);
      }
    }
    if (controller.signal.aborted) return;
    patch((m) => ({ ...m, pending: false, text: clean(result?.text || m.text) || "Sorry — I lost my train of thought. Could you ask that again?", source: result?.source, ms: result?.firstTokenMs }));
    setPhase("idle");
    if (signedIn) postProgress("conversation", world.id);
    if (mentioned && !found.includes(mentioned)) {
      const next = [...found, mentioned];
      setFound(next);
      localStorage.setItem(foundKey(world.id), JSON.stringify(next));
      if (signedIn) postProgress("discovery", world.id, mentioned);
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
    if (voiceOn) sentences(GUIDES[next].greeting).forEach((s) => speaker.current?.say(s, next));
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
    sentences(message.text).forEach((s) => speaker.current?.say(s, message.guide ?? guideId));
  }

  /* ----------------------------------------------------------- listen -- */

  async function startListening() {
    interrupt();
    if (engine.kind === "desktop" && engine.desktop.ok) {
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
      setNotice("Voice input needs Chrome or Edge. You can still type.");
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
  const EngineIcon = engine.kind === "cloud" ? Sparkles : engine.kind === "desktop" ? Laptop : engine.kind === "browser" ? Cpu : BookOpen;
  const explored = world.exhibits.filter((e) => found.includes(e.name)).length;
  const engineDetail = engine.browser.loading
    ? `Preparing on-device AI · ${Math.round(engine.browser.progress * 100)}%`
    : engine.kind === "offline"
      ? "Verified notes"
      : label.detail;
  const voiceDetail = voices.state === "loading" ? `Neural voices · ${Math.round(voices.progress * 100)}%` : voices.state === "ready" ? "Neural voices on" : voices.state === "slow" ? "Browser voices" : "";

  const exhibitList = (
    <ul className="space-y-1">
      {world.exhibits.map((exhibit) => {
        const seen = found.includes(exhibit.name);
        return (
          <li key={exhibit.name}>
            <button
              onClick={() => lookAt(exhibit.name)}
              className={`group flex w-full items-start gap-3 rounded-xl border px-3 py-2.5 text-left transition ${focus === exhibit.name ? "border-white/25 bg-white/[0.08]" : "border-transparent hover:border-line hover:bg-white/[0.05]"}`}
            >
              <span className="mt-1.5 size-2 shrink-0 rounded-full transition" style={{ background: seen ? world.accent : "rgb(255 255 255 / 0.2)", boxShadow: seen ? `0 0 10px ${world.accent}` : undefined }} />
              <span className="min-w-0">
                <span className="block text-sm font-medium">{exhibit.name}</span>
                <span className="mt-0.5 line-clamp-2 block text-xs leading-relaxed text-paper/55">{exhibit.detail}</span>
              </span>
              <Eye className="ml-auto mt-0.5 size-3.5 shrink-0 text-paper/35 opacity-0 transition group-hover:opacity-100" />
            </button>
          </li>
        );
      })}
    </ul>
  );

  return (
    <main className="relative isolate flex h-svh flex-col overflow-hidden" style={{ ["--accent" as string]: world.accent }}>
      {/* ------------------------------------------------------ scene -- */}
      <div className="absolute inset-0 -z-20">
        <Image src={world.scene} alt="" fill priority sizes="100vw" className={`kenburns object-cover transition-opacity duration-1000 ${worldLive ? "opacity-0" : "opacity-60"}`} />
        {hasWorld && (
          <LiveWorld
            world={world.id}
            accent={world.accent}
            guide={guideId}
            exhibits={world.exhibits.map((e) => e.name)}
            mode={exploring ? "explore" : "talk"}
            focus={null}
            onHotspot={(name) => lookAt(name)}
            onReady={() => setWorldLive(true)}
          />
        )}
        <div className={`pointer-events-none absolute inset-0 transition-opacity duration-700 ${exploring ? "opacity-0" : "opacity-100"}`}>
          <div className="absolute inset-0 bg-gradient-to-r from-ink/10 via-ink/25 to-ink/85" />
          <div className="absolute inset-0 bg-gradient-to-t from-ink via-transparent to-ink/50" />
        </div>
        <div className={`vignette pointer-events-none absolute inset-0 transition-opacity duration-700 ${exploring ? "opacity-40" : "opacity-100"}`} />
      </div>

      {/* ---------------------------------------------------- top bar -- */}
      <header className="relative z-30 flex shrink-0 items-center gap-3 px-4 py-3 sm:px-6 lg:py-4">
        <Link href="/" className="glass grid size-10 place-items-center rounded-full text-paper/80 transition hover:bg-white/10 hover:text-paper" aria-label="Back to the portal">
          <ArrowLeft className="size-5" />
        </Link>
        <div className="min-w-0">
          <p className="text-[10px] font-semibold uppercase tracking-[0.26em]" style={{ color: world.accent }}>{world.kicker}</p>
          <h1 className="display truncate text-xl font-light leading-tight sm:text-2xl">{world.title}</h1>
        </div>
        <div className="ml-auto flex items-center gap-1.5">
          {hasWorld && (
            <button
              onClick={() => setExploring((v) => !v)}
              className={`flex h-10 items-center gap-2 rounded-full px-4 text-sm font-semibold transition ${exploring ? "bg-paper text-ink hover:bg-white" : "glass text-paper hover:bg-white/10"}`}
              style={exploring ? undefined : { boxShadow: `inset 0 0 0 1px ${world.accent}66` }}
            >
              {exploring ? <MessageCircle className="size-4" /> : <Footprints className="size-4" style={{ color: world.accent }} />}
              <span className="hidden sm:inline">{exploring ? `Talk to ${guide.name.replace("Professor ", "")}` : "Walk around"}</span>
            </button>
          )}
          <button onClick={() => setShowEngine(true)} className="glass hidden items-center gap-2.5 rounded-full py-1.5 pl-1.5 pr-4 text-left transition hover:bg-white/10 md:flex">
            <span className="grid size-7 place-items-center rounded-full bg-white/10 text-glow">{engine.desktop.checking || engine.browser.loading || (engine.kind === "cloud" && engine.cloud.checking) ? <Loader2 className="size-3.5 animate-spin" /> : <EngineIcon className="size-3.5" />}</span>
            <span>
              <span className="block text-xs font-semibold">{engine.kind === "offline" ? "Knowledge mode" : label.title}</span>
              <span className="block max-w-[17rem] truncate text-[11px] text-paper/55">{engineDetail}{voiceDetail && ` · ${voiceDetail}`}</span>
            </span>
          </button>
          <button onClick={() => setShowEngine(true)} className="glass grid size-10 place-items-center rounded-full text-paper/75 md:hidden" aria-label="AI engine">
            {engine.browser.loading ? <Loader2 className="size-4 animate-spin" /> : <EngineIcon className="size-4" />}
          </button>
          <button onClick={toggleVoice} className="glass grid size-10 place-items-center rounded-full text-paper/75 transition hover:bg-white/10 hover:text-paper" aria-label={voiceOn ? "Mute voice" : "Turn voice on"} title={voiceOn ? "Mute voice" : "Turn voice on"}>
            {voiceOn ? <Volume2 className="size-4" /> : <VolumeX className="size-4" />}
          </button>
          {signedIn ? (
            <Link href="/app" className="glass grid size-10 place-items-center rounded-full text-sm font-bold text-glow transition hover:bg-white/10" aria-label="Your progress">{visitorName[0]?.toUpperCase() ?? <UserRound className="size-4" />}</Link>
          ) : (
            <Link href={`/signup?next=/world/${world.slug}`} className="glass hidden rounded-full px-4 py-2 text-xs font-medium transition hover:bg-white/10 sm:inline-flex">Save progress</Link>
          )}
        </div>
      </header>

      <div className={`relative mx-auto flex min-h-0 w-full max-w-[96rem] flex-1 flex-col gap-3 px-3 pb-3 sm:px-6 sm:pb-5 lg:grid lg:grid-cols-[minmax(0,1fr)_minmax(0,31rem)] lg:grid-rows-[minmax(0,1fr)] lg:gap-8 ${exploring ? "pointer-events-none" : ""}`}>
        {/* ------------------------------------------------ guide stage -- */}
        <section className={`relative h-[30svh] shrink-0 transition-all duration-700 lg:h-auto lg:min-h-0 ${exploring ? "pointer-events-none -translate-x-8 opacity-0" : "opacity-100"}`} aria-hidden={exploring}>
          <div className="absolute bottom-0 left-1/2 h-24 w-[70%] -translate-x-1/2 rounded-[50%] blur-2xl transition-opacity duration-500" style={{ background: `radial-gradient(closest-side, ${world.accent}55, transparent)`, opacity: speaking ? 1 : 0.6 }} />
          <AnimatePresence mode="wait">
            <motion.div key={guideId} initial={{ opacity: 0, x: -24, filter: "blur(10px)" }} animate={{ opacity: 1, x: 0, filter: "blur(0px)" }} exit={{ opacity: 0, x: 24, filter: "blur(10px)" }} transition={{ duration: 0.55, ease: EASE }} className="absolute inset-0">
              <GuideAvatar guide={guideId} level={level} listening={Boolean(listening)} framing="half" priority className="size-full" />
            </motion.div>
          </AnimatePresence>

          {/* nameplate */}
          <div className="absolute bottom-2 left-1 z-10 lg:bottom-8 lg:left-2">
            <div className="glass flex items-center gap-3 rounded-2xl px-4 py-2.5 shadow-2xl shadow-black/40">
              <span className="h-8 w-1 rounded-full" style={{ background: world.accent, boxShadow: `0 0 12px ${world.accent}` }} />
              <div>
                <p className="display text-lg font-light leading-tight lg:text-2xl">{guide.name}</p>
                <p className="flex items-center gap-1.5 text-[11px] text-paper/65 lg:text-xs">
                  <span className={`size-1.5 rounded-full ${busy || speaking || listening ? "animate-pulse" : ""}`} style={{ background: listening ? "#7cb8f2" : busy || speaking ? world.accent : "#6fd3a0" }} />
                  {guide.role} · {status}
                </p>
              </div>
            </div>
            {world.guides.length > 1 && (
              <div className="mt-2 flex gap-1.5" role="tablist" aria-label="Choose a guide">
                {world.guides.map((g) => (
                  <button key={g} role="tab" aria-selected={g === guideId} onClick={() => switchGuide(g)} className={`flex items-center gap-2 rounded-full py-1 pl-1 pr-3 text-xs transition ${g === guideId ? "bg-white/15 text-paper" : "glass text-paper/65 hover:text-paper"}`}>
                    <span className="relative size-6 overflow-hidden rounded-full bg-ink"><Image src={GUIDES[g].portrait} alt="" fill sizes="24px" className="object-cover object-top" /></span>
                    {GUIDES[g].name}
                  </button>
                ))}
              </div>
            )}
          </div>

          {/* look closer */}
          <div className="absolute right-1 top-2 z-10 hidden w-72 lg:block xl:right-6">
            <div className="glass overflow-hidden rounded-2xl shadow-2xl shadow-black/40">
              <button onClick={() => setShowExhibits((v) => !v)} className="flex w-full items-center justify-between px-4 py-3 text-left">
                <span>
                  <span className="block text-[10px] font-semibold uppercase tracking-[0.2em] text-paper/55">Look closer</span>
                  <span className="block text-sm font-medium">{world.exhibitLabel}</span>
                </span>
                <span className="flex items-center gap-2 text-xs text-paper/55">
                  {explored}/{world.exhibits.length}
                  <span className="relative size-7">
                    <svg viewBox="0 0 36 36" className="size-7 -rotate-90"><circle cx="18" cy="18" r="15" fill="none" stroke="rgb(255 255 255 / 0.12)" strokeWidth="3" /><circle cx="18" cy="18" r="15" fill="none" stroke={world.accent} strokeWidth="3" strokeLinecap="round" strokeDasharray={`${(explored / world.exhibits.length) * 94.2} 94.2`} /></svg>
                  </span>
                </span>
              </button>
              <AnimatePresence initial={false}>
                {showExhibits && (
                  <motion.div initial={{ height: 0 }} animate={{ height: "auto" }} exit={{ height: 0 }} transition={{ duration: 0.35, ease: EASE }} className="overflow-hidden">
                    <div className="scrollbar-thin max-h-[46svh] overflow-y-auto px-1.5 pb-2">{exhibitList}</div>
                  </motion.div>
                )}
              </AnimatePresence>
            </div>
          </div>
        </section>

        {/* ------------------------------------------------ conversation -- */}
        <section className={`glass pointer-events-auto relative flex min-h-0 flex-col overflow-hidden rounded-3xl shadow-2xl shadow-black/50 transition-all duration-700 lg:flex-none ${exploring ? "mt-auto h-[42svh] flex-none !bg-[#0b0b12]/85 lg:col-start-2 lg:h-[50svh] lg:self-end" : "flex-1"}`}>
          {engine.browser.loading && (
            <div className="border-b border-line px-4 py-2.5 sm:px-5">
              <div className="flex items-center justify-between text-[11px] text-paper/60">
                <span>Preparing {guide.name.replace("Professor ", "")}&apos;s mind in your browser — answering from verified notes meanwhile</span>
                <span className="tabular-nums">{Math.round(engine.browser.progress * 100)}%</span>
              </div>
              <div className="mt-1.5 h-1 overflow-hidden rounded-full bg-white/10"><div className="h-full rounded-full transition-all duration-500" style={{ width: `${Math.max(2, Math.round(engine.browser.progress * 100))}%`, background: world.accent }} /></div>
            </div>
          )}
          {engine.kind === "offline" && !engine.browser.loading && !engine.cloud.checking && (localStorage.getItem(ENGINE_KEY) ?? "") !== "offline" && (
            <button onClick={() => setShowEngine(true)} className="border-b border-line px-4 py-2.5 text-left text-[11px] text-paper/65 transition hover:bg-white/[0.04] sm:px-5">
              <span className="font-semibold text-glow">Knowledge mode.</span> Live AI is unavailable right now, so answers come from verified notes. Tap to choose another engine.
            </button>
          )}

          <div ref={scroller} className="scrollbar-thin flex-1 space-y-4 overflow-y-auto px-4 py-5 sm:px-5" aria-live="polite">
            <AnimatePresence initial={false}>
              {messages.map((m) =>
                m.role === "note" ? (
                  <motion.p key={m.id} initial={{ opacity: 0 }} animate={{ opacity: 1 }} className="text-center text-[10px] uppercase tracking-[0.2em] text-paper/40">{m.text}</motion.p>
                ) : m.role === "user" ? (
                  <motion.div key={m.id} initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} className="flex justify-end">
                    <p className="max-w-[85%] whitespace-pre-wrap rounded-2xl rounded-br-md bg-paper px-4 py-2.5 text-[15px] leading-relaxed text-ink">{m.text}</p>
                  </motion.div>
                ) : (
                  <motion.div key={m.id} initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.35 }} className="group flex items-end gap-2.5">
                    <span className="relative size-8 shrink-0 overflow-hidden rounded-full border border-white/15 bg-ink">
                      <Image src={GUIDES[m.guide ?? guideId].portrait} alt="" fill sizes="32px" className="object-cover object-top" />
                    </span>
                    <div className="max-w-[85%]">
                      <div className="rounded-2xl rounded-bl-md border border-line bg-black/30 px-4 py-2.5 text-[15px] leading-relaxed">
                        {m.text ? (
                          <p className="whitespace-pre-wrap">{m.text}{m.pending && <span className="ml-0.5 inline-block h-4 w-0.5 translate-y-0.5 animate-pulse" style={{ background: world.accent }} />}</p>
                        ) : (
                          <span className="typing flex gap-1 py-1.5" aria-label={`${GUIDES[m.guide ?? guideId].name} is thinking`}>
                            <span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" />
                          </span>
                        )}
                      </div>
                      {!m.pending && m.text && (
                        <div className="mt-1 flex items-center gap-2 pl-1 text-[11px] text-paper/40 opacity-0 transition group-hover:opacity-100">
                          <span>{GUIDES[m.guide ?? guideId].name}</span>
                          {m.ms != null && m.ms > 0 && <span>· first words in {(m.ms / 1000).toFixed(1)}s</span>}
                          <button onClick={() => replay(m)} className="inline-flex items-center gap-1 rounded px-1 hover:text-paper/75" aria-label="Play this answer aloud"><Volume2 className="size-3" /> Play</button>
                        </div>
                      )}
                    </div>
                  </motion.div>
                ),
              )}
            </AnimatePresence>
            {interim && <p className="text-right text-[15px] italic text-paper/55">{interim}…</p>}
          </div>

          {showSuggestions && (
            <div className="scrollbar-thin flex gap-2 overflow-x-auto px-4 pb-3 sm:px-5">
              <button onClick={() => setShowExhibits(true)} className="shrink-0 rounded-full border border-line bg-white/[0.04] px-3.5 py-1.5 text-sm text-paper/80 transition hover:bg-white/[0.08] lg:hidden"><Eye className="mr-1 inline size-3.5" /> {world.exhibitLabel}</button>
              {world.suggestions.filter((s) => !messages.some((m) => m.role === "user" && m.text === s)).map((s) => (
                <button key={s} onClick={() => void ask(s)} className="shrink-0 rounded-full border border-line bg-white/[0.04] px-3.5 py-1.5 text-sm text-paper/80 transition hover:border-white/20 hover:bg-white/[0.08] hover:text-paper">{s}</button>
              ))}
            </div>
          )}

          <form
            onSubmit={(e) => {
              e.preventDefault();
              void ask(input);
            }}
            className="border-t border-line p-3"
          >
            <div className="flex items-end gap-2 rounded-2xl border border-line bg-black/30 p-1.5 transition focus-within:border-white/25">
              <button
                type="button"
                onClick={() => (listening ? void finishListening() : void startListening())}
                disabled={listening === "transcribing"}
                className={`relative grid size-10 shrink-0 place-items-center rounded-xl transition ${listening ? "bg-[#7cb8f2] text-ink" : "text-paper/75 hover:bg-white/5 hover:text-paper"}`}
                aria-label={listening ? "Stop listening" : "Speak to your guide"}
                title={listening ? "Stop listening" : "Speak"}
              >
                {listening === "transcribing" ? <Loader2 className="size-5 animate-spin" /> : listening ? <Square className="size-4 fill-current" /> : <Mic className="size-5" />}
                {listening && listening !== "transcribing" && <span className="ring-pulse absolute inset-0 rounded-xl border-2 border-[#7cb8f2]" />}
              </button>
              <textarea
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
                className="max-h-32 min-h-10 flex-1 resize-none bg-transparent px-1 py-2.5 text-[15px] outline-none placeholder:text-paper/40 focus-visible:outline-none [field-sizing:content]"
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
            <p className="mt-2 px-1 text-center text-[10px] text-paper/40">
              {guide.name} is a fictional AI guide and can make mistakes.{engine.kind === "cloud" ? " Live AI answers with a hosted open model." : engine.kind === "offline" ? " Answers come from verified notes." : " Everything runs on this device."}
            </p>
          </form>
        </section>
      </div>

      <AnimatePresence>
        {exploring && (
          <motion.div initial={{ opacity: 0, y: -8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }} transition={{ delay: 0.6 }} className="glass pointer-events-none fixed left-1/2 top-20 z-30 hidden -translate-x-1/2 items-center gap-3 rounded-full px-5 py-2 text-xs text-paper/80 sm:flex">
            <span><b className="text-paper">Drag</b> to look</span><span className="text-paper/30">·</span>
            <span><b className="text-paper">W A S D</b> or <b className="text-paper">tap the ground</b> to walk</span><span className="text-paper/30">·</span>
            <span>Tap a <b style={{ color: world.accent }}>marker</b> to ask {guide.name.replace("Professor ", "")}</span>
          </motion.div>
        )}
        {notice && (
          <motion.div initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: 16 }} className="glass fixed bottom-6 left-1/2 z-[80] -translate-x-1/2 rounded-full px-5 py-2.5 text-sm shadow-2xl" role="status">
            {notice}
          </motion.div>
        )}
        {showExhibits && (
          <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} className="fixed inset-0 z-[70] bg-black/60 backdrop-blur-sm lg:hidden" onClick={() => setShowExhibits(false)}>
            <motion.div initial={{ y: "100%" }} animate={{ y: 0 }} exit={{ y: "100%" }} transition={{ type: "spring", damping: 30, stiffness: 300 }} onClick={(e) => e.stopPropagation()} className="glass absolute inset-x-0 bottom-0 max-h-[75svh] overflow-y-auto rounded-t-3xl p-4">
              <div className="mb-3 flex items-center justify-between px-2">
                <p className="font-semibold">{world.exhibitLabel} · {explored}/{world.exhibits.length}</p>
                <button onClick={() => setShowExhibits(false)} className="rounded-full p-1.5 hover:bg-white/10" aria-label="Close"><X className="size-5" /></button>
              </div>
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
