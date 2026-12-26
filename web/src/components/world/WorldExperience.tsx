"use client";

import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AnimatePresence, motion } from "motion/react";
import {
  ArrowLeft, ArrowUp, BookOpen, ChevronDown, ChevronUp, Cpu, Eye, Footprints, HelpCircle, Laptop, Loader2, MessageCircle, Mic, Settings2, Sparkles, Square, UserRound, Volume2, VolumeX,
} from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { GUIDES, WORLDS, worldBySlug, type GuideId, type World } from "@/lib/content";
import { chat, CloudRefused, loadBrowserModel, probeCloud, probeDesktop, type ChatResult, type EngineKind } from "@/lib/engine/engine";
import { browserRecognitionAvailable, listenInBrowser, sentences, Speaker, transcribeWithRuntime, WavRecorder } from "@/lib/engine/voice";
import { loadKokoro, onKokoro, kokoroState, shouldAutoLoadVoices } from "@/lib/engine/kokoro";
import type { Turn } from "@/lib/engine/knowledge";
import { readJournal, rememberVisit, saveTakeaway, takeawayFrom, type JournalEntry } from "@/lib/journal";
import { travelRequest } from "@/lib/intent";
import { applyPrefs, readPrefs, reducedMotion, setPrefs, usePrefs } from "@/lib/prefs";
import { useHydrated } from "@/lib/use-hydrated";
import { GuideAvatar } from "@/components/guide/GuideAvatar";
import { guideModel } from "@/lib/guide-assets";
import { preloadAvatar } from "@/components/guide/avatar-scene";
import { EnginePanel, engineLabel, fallbackKind, type EngineState } from "./EnginePanel";
import { LiveWorld, type LiveWorldApi, type ViewRequest } from "./LiveWorld";
import { HelpSheet, SettingsSheet } from "./ExperienceSheets";
import { DestinationCard, JournalSheet } from "./JournalSheet";
import { WORLDS_3D } from "@/lib/worlds3d";
import type { Insets } from "./world-scene";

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
type SheetState = null | "settings" | "engine" | "help" | { journal: "list" | "postcard" | "quiz" } | { destination: World };

const ENGINE_KEY = "lumen.engine";
const uid = () => Math.random().toString(36).slice(2, 10);
let requestSeq = 0;
/** Monotonic id so repeated requests for the same view still fire. */
const nextRequest = () => ++requestSeq;
const timestamp = () => Date.now();
const EASE = [0.22, 1, 0.36, 1] as const;
const short = (name: string) => name.replace("Professor ", "");

/** Removes formatting a small model sometimes adds despite instructions. */
const clean = (text: string) =>
  text.replace(/\*\*?|__|`|#+\s/g, "").replace(/^\s*(?:[A-Z][a-z]+ ?){1,2}:\s+/, "").replace(/\s+([,.!?])/g, "$1").trim();

// Kept here as an export too; it lives with the speech code so the portal needn't load this screen.
export { sentences };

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
  const router = useRouter();
  const world = worldBySlug(slug)!;
  const isHub = world.id === "general_assistant";
  const storageKey = `lumen.chat.${world.id}`;
  const prefs = usePrefs();
  const voiceOn = prefs.voice;
  const [saved] = useState(() => readSaved(storageKey, world.guides));
  const [guideId, setGuideId] = useState<GuideId>(saved?.guide ?? world.guides[0]);
  const guide = GUIDES[guideId];
  const [messages, setMessages] = useState<Message[]>(() => saved?.messages ?? [{ id: "greeting", role: "guide", guide: world.guides[0], text: GUIDES[world.guides[0]].greeting }]);
  const [phase, setPhase] = useState<Phase>("idle");
  const [speaking, setSpeaking] = useState(false);
  const [listening, setListening] = useState<Listening>(false);
  const [interim, setInterim] = useState("");
  const [input, setInput] = useState("");
  const [found, setFound] = useState<string[]>(() => readFound(world.id, discovered));
  const [journal, setJournal] = useState<Record<string, JournalEntry>>(() => readJournal(world.id));
  const [focus, setFocus] = useState<string | null>(null);
  const [notice, setNotice] = useState("");
  const [announce, setAnnounce] = useState("");
  const [sheet, setSheet] = useState<SheetState>(null);
  const [exploring, setExploring] = useState(false);
  const [collapsed, setCollapsed] = useState(false);
  const [request, setRequest] = useState<ViewRequest>(null);
  const [viewing, setViewing] = useState<string | null>(null);
  const [gazed, setGazed] = useState<string | null>(null);
  const [navigating, setNavigating] = useState<World | null>(null);
  const hasWorld = Boolean(WORLDS_3D[world.id]);
  const [worldLive, setWorldLive] = useState(false);
  const [worldFailed, setWorldFailed] = useState(!hasWorld);
  const [loading, setLoading] = useState({ pct: 0.04, label: "Opening the door" });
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
  const textarea = useRef<HTMLTextAreaElement>(null);
  const panel = useRef<HTMLElement>(null);
  const topBar = useRef<HTMLElement>(null);
  const modeSwitch = useRef<HTMLDivElement>(null);
  const engineKind = useRef<EngineKind>("cloud");
  const desktopVoice = useRef(false);
  const insets = useRef<Insets>({ right: 0, bottom: 0 });
  const worldApi = useRef<LiveWorldApi | null>(null);
  const live = useRef({ phase, listening });

  useEffect(() => {
    live.current = { phase, listening };
  }, [phase, listening]);

  /* ------------------------------------------------------------ setup -- */

  useEffect(() => {
    applyPrefs();
    rememberVisit(world.slug);
    speaker.current = new Speaker(() => (engineKind.current === "desktop" && desktopVoice.current ? "desktop" : "kokoro"), setSpeaking);
    if (signedIn) postProgress("visit", world.id);
    world.guides.forEach((g) => preloadAvatar(guideModel(g)));
    const off = onKokoro((state, progress) => setVoices({ state, progress }));
    return () => {
      off();
      speaker.current?.stop();
      abort.current?.abort();
      stopBrowserListening.current?.();
    };
  }, [world.id, world.slug, world.guides, signedIn]);

  // Studio voices (~88 MB) load once the world is on screen, and only where it's sensible.
  useEffect(() => {
    if (!worldLive && !worldFailed) return;
    const t = setTimeout(() => {
      if (shouldAutoLoadVoices()) void loadKokoro();
    }, 1500);
    return () => clearTimeout(t);
  }, [worldLive, worldFailed]);

  useEffect(() => {
    if (phase === "idle") sessionStorage.setItem(storageKey, JSON.stringify({ guide: guideId, messages: messages.slice(-40) }));
  }, [messages, guideId, phase, storageKey]);

  useEffect(() => {
    engineKind.current = engine.kind;
    desktopVoice.current = Boolean(engine.desktop.voice);
  }, [engine.kind, engine.desktop.voice]);

  // Keep the camera framing clear of the conversation panel.
  useEffect(() => {
    const measure = () => {
      const el = panel.current;
      if (!el) return;
      const r = el.getBoundingClientRect();
      const w = window.innerWidth;
      const h = window.innerHeight;
      const top = Math.max(topBar.current?.getBoundingClientRect().bottom ?? 0, modeSwitch.current?.getBoundingClientRect().bottom ?? 0);
      insets.current = w >= 1024 ? { right: Math.max(0, w - r.left + 12), bottom: 0, top } : { right: 0, bottom: Math.max(0, h - r.top + 6), top: top + 4 };
    };
    measure();
    const ro = new ResizeObserver(measure);
    if (panel.current) ro.observe(panel.current);
    if (topBar.current) ro.observe(topBar.current);
    window.addEventListener("resize", measure);
    return () => {
      ro.disconnect();
      window.removeEventListener("resize", measure);
    };
  }, [exploring, collapsed]);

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
    scroller.current?.scrollTo({ top: scroller.current.scrollHeight, behavior: reducedMotion() ? "auto" : "smooth" });
  }, [messages, interim]);

  useEffect(() => {
    if (!notice) return;
    const t = setTimeout(() => setNotice(""), 4800);
    return () => clearTimeout(t);
  }, [notice]);

  const level = useCallback(() => speaker.current?.level ?? 0, []);
  const getListening = useCallback(() => Boolean(live.current.listening), []);
  const getThinking = useCallback(() => live.current.phase === "thinking", []);
  const getReduced = useCallback(() => reducedMotion(readPrefs()), []);
  const getInsets = useCallback(() => insets.current, []);
  const capture = useCallback(() => worldApi.current?.capture() ?? null, []);

  /* ------------------------------------------------------------- talk -- */

  function say(text: string, as: GuideId) {
    if (voiceOn) sentences(text).forEach((s) => speaker.current?.say(s, as));
  }

  function navigateTo(dest: World) {
    if (navigating) return;
    speaker.current?.stop();
    setNavigating(dest);
    router.prefetch(`/world/${dest.slug}`);
    setTimeout(() => router.push(`/world/${dest.slug}`), reducedMotion() ? 150 : 1100);
  }

  async function ask(raw: string, exhibit?: string) {
    const query = raw.trim();
    if (!query) return;
    abort.current?.abort();
    speaker.current?.stop();
    const speakingAs = guideId;

    // Travel requests are actions, so they're handled here and reported truthfully.
    const travel = exhibit ? null : travelRequest(query, world.id);
    if (travel) {
      const inside = travel.already ? world.exhibits.find((e) => query.toLowerCase().includes(e.name.toLowerCase().replace(/^the /, ""))) : undefined;
      const reply = travel.already
        ? inside
          ? `Of course — here's ${inside.name.replace(/^The /, "the ")}.`
          : `We're already in ${world.title.replace(/^The /, "the ")}. Want to look around, or shall I take you somewhere else?`
        : `Let's go — taking you to ${travel.world.title.replace(/^The /, "the ")}.`;
      setMessages((m) => [...m, { id: uid(), role: "user", text: query }, { id: uid(), role: "guide", guide: speakingAs, text: reply, source: "action" }]);
      setInput("");
      setAnnounce(`${GUIDES[speakingAs].name}: ${reply}`);
      say(reply, speakingAs);
      if (inside) showExhibit(inside.name);
      else if (!travel.already) navigateTo(travel.world);
      return;
    }

    const controller = new AbortController();
    abort.current = controller;
    const replyId = uid();
    const lower = query.toLowerCase();
    const mentioned = exhibit ?? world.exhibits.find((e) => lower.includes(e.name.toLowerCase().replace(/^the /, "")))?.name;
    const looking = !mentioned && exploring && gazed && /\b(this|that|it|here|these|those)\b/.test(lower) ? gazed : null;
    const subject = mentioned ?? looking ?? undefined;
    const history: Turn[] = messages
      .filter((m) => (m.role === "user" || m.role === "guide") && m.text && !m.pending)
      .slice(-6)
      .map((m) => ({ role: m.role === "user" ? "user" : "assistant", content: m.text }));

    if (!exploring && !subject && viewing) {
      setViewing(null);
      setRequest({ kind: "guide", at: nextRequest() });
    }
    setMessages((m) => [...m, { id: uid(), role: "user", text: query }, { id: replyId, role: "guide", guide: speakingAs, text: "", pending: true }]);
    setInput("");
    setPhase("thinking");

    const patch = (fn: (m: Message) => Message) => setMessages((all) => all.map((m) => (m.id === replyId ? fn(m) : m)));
    const run = (kind: EngineKind) =>
      chat(kind, {
        world: world.id, guide: speakingAs, query, history, focus: subject ?? focus ?? undefined, visitorName: visitorName || undefined, signal: controller.signal,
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
      } else if (engine.kind === "cloud") {
        // A refusal (no access or credit) lasts: stop trying Live AI for this visit. Busy or slow
        // answers only fall back for this one question.
        const refused = error instanceof CloudRefused;
        if (refused) setEngine((e) => ({ ...e, cloud: { ...e.cloud, ok: false }, kind: fallbackKind({ ...e, cloud: { ...e.cloud, ok: false } }) }));
        if (engine.browser.ready) {
          setNotice(refused ? "Live AI isn't available right now — answering on this device." : "The online guide is busy — answering on this device.");
          patch((m) => ({ ...m, text: "" }));
          result = await run("browser").catch(() => null);
        } else {
          setNotice(refused ? "Live AI isn't available on this site right now — answering from verified notes." : (error as Error).message || "Live AI didn't answer — replying from verified notes.");
        }
      } else {
        setNotice((error as Error).message || "Live AI didn't answer — replying from verified notes.");
      }
      if (!result) {
        patch((m) => ({ ...m, text: "" }));
        result = await run("offline").catch(() => null);
      }
    }
    if (controller.signal.aborted) return;
    const finalText = clean(result?.text || "") || "Sorry — I lost my train of thought. Could you ask that again?";
    patch((m) => ({ ...m, pending: false, text: clean(result?.text || m.text) || finalText, source: result?.source, ms: result?.firstTokenMs }));
    setPhase("idle");
    setAnnounce(`${GUIDES[speakingAs].name}: ${finalText}`);
    if (signedIn) postProgress("conversation", world.id);
    if (subject && result?.text) {
      setJournal(saveTakeaway(world.id, { name: subject, takeaway: takeawayFrom(finalText), guide: speakingAs, at: timestamp() }));
      if (!found.includes(subject)) {
        const next = [...found, subject];
        setFound(next);
        localStorage.setItem(foundKey(world.id), JSON.stringify(next));
        if (signedIn) postProgress("discovery", world.id, subject);
      }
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
    setViewing(null);
    setMessages((m) => [...m, { id: uid(), role: "note", text: `${GUIDES[next].name} joins the conversation` }, { id: uid(), role: "guide", guide: next, text: GUIDES[next].greeting }]);
    say(GUIDES[next].greeting, next);
  }

  function showExhibit(name: string) {
    setFocus(name);
    setRequest({ kind: "exhibit", name, at: nextRequest() });
    if (!exploring) setViewing(name);
  }

  function lookAt(name: string) {
    const destination = isHub ? WORLDS.find((w) => w.title === name) : undefined;
    if (destination) {
      setSheet({ destination });
      return;
    }
    setSheet(null);
    showExhibit(name);
    void ask(world.id === "cafe" ? `Tell me about the ${name}.` : `Tell me about ${name.replace(/^The /, "the ")}.`, name);
  }

  function backToGuide() {
    setViewing(null);
    setRequest({ kind: "guide", at: nextRequest() });
  }

  function replay(message: Message) {
    speaker.current?.stop();
    sentences(message.text).forEach((s) => speaker.current?.say(s, message.guide ?? guideId));
  }

  function setMode(next: boolean) {
    setExploring(next);
    setCollapsed(next);
    setViewing(null);
  }

  /* ----------------------------------------------------------- listen -- */

  async function startListening() {
    interrupt();
    if (engine.kind === "desktop" && engine.desktop.ok) {
      const rec = new WavRecorder();
      try {
        await rec.start();
      } catch {
        setNotice("Microphone access was blocked. Allow it in your browser's site settings, or type instead.");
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
      setNotice("Voice input needs Chrome, Edge or Safari. You can still type.");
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

  /* -------------------------------------------------------- shortcuts -- */

  const keyActions = useRef({ toggle: () => {}, mic: () => {}, journal: () => {}, help: () => {}, stop: () => {}, sheetOpen: false });
  useEffect(() => {
    keyActions.current = {
      toggle: () => hasWorld && !worldFailed && setMode(!exploring),
      mic: () => (listening ? void finishListening() : void startListening()),
      journal: () => setSheet({ journal: "list" }),
      help: () => setSheet("help"),
      stop: () => interrupt(),
      // From state rather than the DOM: a closed sheet stays on screen while it animates out.
      sheetOpen: sheet !== null,
    };
  });
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const el = document.activeElement as HTMLElement | null;
      if (e.ctrlKey || e.metaKey || e.altKey || keyActions.current.sheetOpen) return;
      if (el && (el.tagName === "INPUT" || el.tagName === "TEXTAREA" || el.isContentEditable)) {
        if (e.key === "Escape") el.blur();
        return;
      }
      if (e.key === "/") {
        e.preventDefault();
        textarea.current?.focus();
      } else if (e.key === "?") keyActions.current.help();
      else if (e.key === "Escape") keyActions.current.stop();
      else if (e.key.toLowerCase() === "t") keyActions.current.toggle();
      else if (e.key.toLowerCase() === "m") keyActions.current.mic();
      else if (e.key.toLowerCase() === "j") keyActions.current.journal();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  /* ----------------------------------------------------------- render -- */

  const label = engineLabel(engine);
  const busy = phase !== "idle";
  const status = listening === "transcribing" ? "Understanding you…" : listening ? "Listening…" : phase === "thinking" ? "Thinking…" : speaking ? "Speaking" : phase === "streaming" ? "Answering" : "Ready to talk";
  const statusColor = listening ? "#7cb8f2" : busy || speaking ? world.accent : "#6fd3a0";
  const showSuggestions = !busy && messages.filter((m) => m.role === "user").length < 2;
  const EngineIcon = engine.kind === "cloud" ? Sparkles : engine.kind === "desktop" ? Laptop : engine.kind === "browser" ? Cpu : BookOpen;
  const explored = world.exhibits.filter((e) => found.includes(e.name)).length;
  const engineChecking = engine.desktop.checking || engine.browser.loading || (engine.kind === "cloud" && engine.cloud.checking);
  const engineTitle = engine.kind === "offline" ? "Knowledge mode" : label.title;
  const engineDetail = engine.browser.loading ? `Preparing on-device AI · ${Math.round(engine.browser.progress * 100)}%` : engine.kind === "offline" ? "Answers from verified notes" : label.detail;
  const lastGuide = [...messages].reverse().find((m) => m.role === "guide");
  const reduced = getReduced();
  const exhibitsForWorld = world.exhibits.map((e) => ({ name: e.name, accent: isHub ? WORLDS.find((w) => w.title === e.name)?.accent : undefined }));

  return (
    <main
      className="relative isolate h-svh overflow-hidden bg-ink"
      style={{ ["--accent" as string]: world.accent, ["--chat-text" as string]: prefs.textSize === "xl" ? "19px" : prefs.textSize === "lg" ? "17px" : "15px" }}
      data-world-ready={worldLive ? "1" : "0"}
      data-mode={exploring ? "explore" : "talk"}
    >
      {/* ------------------------------------------------------ scene -- */}
      <div className="absolute inset-0 -z-10">
        <Image src={world.scene} alt="" fill priority sizes="100vw" className={`object-cover transition-opacity duration-1000 ${worldLive ? "opacity-0" : "opacity-45"} ${reduced ? "" : "kenburns"}`} />
        {hasWorld && !worldFailed && (
          <LiveWorld
            world={world.id}
            accent={world.accent}
            guides={world.guides}
            active={guideId}
            exhibits={exhibitsForWorld}
            mode={exploring ? "explore" : "talk"}
            request={request}
            level={level}
            listening={getListening}
            thinking={getThinking}
            reducedMotion={getReduced}
            insets={getInsets}
            onHotspot={lookAt}
            onGaze={setGazed}
            onProgress={(pct, text) => setLoading({ pct, label: text })}
            onReady={() => setWorldLive(true)}
            onError={() => setWorldFailed(true)}
            apiRef={worldApi}
          />
        )}
        {/* Until the world is ready (or if it can't start), the guide stands in front of the still scene. */}
        <AnimatePresence>
          {!worldLive && (
            <motion.div key={`stand-${guideId}`} initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0, transition: { duration: 0.9 } }} className="absolute inset-x-0 bottom-[42svh] top-16 lg:bottom-0 lg:right-[min(29rem,40vw)] lg:top-0">
              <div className="absolute bottom-0 left-1/2 h-24 w-[60%] -translate-x-1/2 rounded-[50%] blur-2xl" style={{ background: `radial-gradient(closest-side, ${world.accent}55, transparent)` }} />
              <GuideAvatar guide={guideId} level={level} listening={Boolean(listening)} framing="half" priority className="size-full" />
            </motion.div>
          )}
        </AnimatePresence>
        <div className="pointer-events-none absolute inset-x-0 top-0 h-36 bg-gradient-to-b from-ink/75 to-transparent" />
        <div className={`pointer-events-none absolute inset-y-0 right-0 hidden w-[42rem] bg-gradient-to-l from-ink/55 to-transparent transition-opacity duration-700 lg:block ${exploring ? "opacity-0" : "opacity-100"}`} />
        <div className="pointer-events-none absolute inset-x-0 bottom-0 h-56 bg-gradient-to-t from-ink/70 to-transparent lg:hidden" />
      </div>

      {/* ---------------------------------------------------- top bar -- */}
      <header ref={topBar} className="absolute inset-x-0 top-0 z-30 flex items-center gap-2 px-3 py-3 sm:gap-3 sm:px-5 sm:py-4">
        <Link href="/" className="hud flex h-11 shrink-0 items-center gap-2 rounded-full pl-3 pr-3 text-sm font-medium text-paper/85 transition hover:text-paper sm:pr-4" aria-label="Back to all worlds">
          <ArrowLeft className="size-5" /> <span className="hidden sm:inline">Worlds</span>
        </Link>
        <div className="min-w-0">
          <p className="text-[10px] font-semibold uppercase tracking-[0.26em]" style={{ color: world.accent }}>{world.kicker}</p>
          <h1 className="display truncate text-lg font-light leading-tight sm:text-2xl">{world.title}</h1>
        </div>

        {hasWorld && !worldFailed && (
          <div role="radiogroup" aria-label="How you explore" className="hud mx-auto hidden h-11 items-center rounded-full p-1 md:flex">
            {[
              { on: false, icon: MessageCircle, text: `Talk with ${short(guide.name)}` },
              { on: true, icon: Footprints, text: "Walk around" },
            ].map((o) => (
              <button
                key={o.text}
                role="radio"
                aria-checked={exploring === o.on}
                onClick={() => setMode(o.on)}
                className={`flex h-9 items-center gap-2 rounded-full px-4 text-sm font-semibold transition ${exploring === o.on ? "bg-paper text-ink" : "text-paper/75 hover:text-paper"}`}
              >
                <o.icon className="size-4" /> {o.text}
              </button>
            ))}
          </div>
        )}

        <div className="ml-auto flex shrink-0 items-center gap-1.5">
          <button onClick={() => setSheet("engine")} className="hud hidden h-11 items-center gap-2 rounded-full pl-2 pr-4 text-left transition hover:bg-white/10 sm:flex" aria-label={`Answers: ${engineTitle}. ${engineDetail}`}>
            <span className="grid size-7 place-items-center rounded-full bg-white/10 text-glow">{engineChecking ? <Loader2 className="size-3.5 animate-spin" /> : <EngineIcon className="size-3.5" />}</span>
            <span className="text-xs font-semibold">{engineTitle}</span>
          </button>
          <button onClick={() => setSheet({ journal: "list" })} className="hud flex h-11 items-center gap-2 rounded-full px-3 text-sm transition hover:bg-white/10" aria-label={`Journal: ${explored} of ${world.exhibits.length} ${world.exhibitLabel.toLowerCase()} discovered`}>
            <BookOpen className="size-4" style={{ color: world.accent }} />
            <span className="tabular-nums text-xs font-semibold">{explored}/{world.exhibits.length}</span>
          </button>
          <button onClick={() => setSheet("settings")} className="hud grid size-11 place-items-center rounded-full text-paper/80 transition hover:bg-white/10 hover:text-paper" aria-label="Settings">
            <Settings2 className="size-[18px]" />
          </button>
          {signedIn ? (
            <Link href="/app" className="hud hidden size-11 place-items-center rounded-full text-sm font-bold text-glow transition hover:bg-white/10 sm:grid" aria-label="Your progress">{visitorName[0]?.toUpperCase() ?? <UserRound className="size-4" />}</Link>
          ) : (
            <Link href={`/signup?next=/world/${world.slug}`} className="hud hidden h-11 items-center rounded-full px-4 text-xs font-medium transition hover:bg-white/10 xl:inline-flex">Save progress</Link>
          )}
        </div>
      </header>

      {/* ------------------------------------------- mode switch (mobile) -- */}
      {hasWorld && !worldFailed && (
        <div ref={modeSwitch} className="absolute left-3 top-[4.6rem] z-30 md:hidden">
          <button onClick={() => setMode(!exploring)} className="hud flex h-10 items-center gap-2 rounded-full px-4 text-xs font-semibold" aria-pressed={exploring}>
            {exploring ? <MessageCircle className="size-4" /> : <Footprints className="size-4" style={{ color: world.accent }} />} {exploring ? `Talk with ${short(guide.name)}` : "Walk around"}
          </button>
        </div>
      )}

      {/* ------------------------------------------------- loading state -- */}
      <AnimatePresence>
        {hasWorld && !worldLive && !worldFailed && (
          <motion.div initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} className="hud absolute left-3 top-[7.6rem] z-20 w-64 rounded-2xl px-4 py-3 sm:left-5 md:top-24" role="status" aria-live="polite">
            <p className="flex items-center justify-between text-xs font-medium text-paper/85">
              <span>Building {world.title.replace(/^The /, "the ")}</span>
              <span className="tabular-nums text-paper/55">{Math.round(loading.pct * 100)}%</span>
            </p>
            <div className="mt-2 h-1 overflow-hidden rounded-full bg-white/10">
              <div className="h-full rounded-full transition-all duration-500" style={{ width: `${Math.max(4, loading.pct * 100)}%`, background: world.accent }} />
            </div>
            <p className="mt-1.5 text-[11px] text-paper/55">{loading.label}… you can start talking now.</p>
          </motion.div>
        )}
        {worldFailed && hasWorld && (
          <motion.p initial={{ opacity: 0 }} animate={{ opacity: 1 }} className="hud absolute left-3 top-[7.6rem] z-20 max-w-xs rounded-2xl px-4 py-3 text-xs leading-relaxed text-paper/75 sm:left-5 md:top-24" role="status">
            The 3D world couldn&apos;t start on this device, so you&apos;re seeing a still view. Conversation works as normal.
          </motion.p>
        )}
      </AnimatePresence>

      {/* -------------------------------------------- in-world prompts -- */}
      <AnimatePresence>
        {viewing && !exploring && (
          <motion.button key="back" initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} onClick={backToGuide} className="hud absolute bottom-[calc(48svh+0.5rem)] left-3 z-20 flex h-11 items-center gap-2 rounded-full px-4 text-sm font-medium sm:left-5 lg:bottom-6">
            <ArrowLeft className="size-4" /> Back to {short(guide.name)}
          </motion.button>
        )}
        {exploring && gazed && (
          <motion.button key={`gaze-${gazed}`} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} onClick={() => lookAt(gazed)} className="hud absolute left-1/2 top-[5.4rem] z-20 flex h-11 -translate-x-1/2 items-center gap-2.5 rounded-full pl-2 pr-4 text-sm md:top-[5.2rem]">
            <span className="grid size-7 place-items-center rounded-full" style={{ background: `${world.accent}33`, color: world.accent }}><Eye className="size-4" /></span>
            <span>Looking at <b>{gazed}</b></span>
            <kbd className="hidden rounded-md border border-white/25 px-1.5 text-[11px] text-paper/70 sm:inline">E</kbd>
            <span className="text-paper/60">to ask</span>
          </motion.button>
        )}
        {exploring && !gazed && (
          <motion.div key="hint" initial={{ opacity: 0, y: -6 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} transition={{ delay: 0.5 }} className="hud pointer-events-none absolute left-1/2 top-[5.4rem] z-20 hidden -translate-x-1/2 items-center gap-3 rounded-full px-5 py-2.5 text-xs text-paper/80 md:flex">
            <span><b className="text-paper">Drag</b> to look</span><span className="text-paper/30">·</span>
            <span><b className="text-paper">W A S D</b> or <b className="text-paper">tap the ground</b> to walk</span><span className="text-paper/30">·</span>
            <span>Tap a <b style={{ color: world.accent }}>marker</b> to ask</span>
          </motion.div>
        )}
      </AnimatePresence>

      {/* ------------------------------------------------ conversation -- */}
      <section
        ref={panel}
        aria-label={`Conversation with ${guide.name}`}
        className={`panel absolute z-20 flex flex-col overflow-hidden rounded-[1.6rem] transition-[top,height,max-height] duration-500 inset-x-2 bottom-2 lg:inset-x-auto lg:bottom-4 lg:right-4 lg:w-[min(27rem,38vw)] ${collapsed ? "max-h-[38svh] lg:top-auto" : "h-[46svh] lg:top-[5.25rem] lg:h-auto"}`}
      >
        {/* guide header */}
        <div className="flex items-center gap-3 border-b border-line px-4 py-3">
          {world.guides.length > 1 ? (
            <div className="flex gap-1.5" role="tablist" aria-label="Choose who to talk to">
              {world.guides.map((g) => (
                <button key={g} role="tab" aria-selected={g === guideId} onClick={() => switchGuide(g)} className={`flex min-h-10 items-center gap-2 rounded-full py-1 pl-1 pr-3 text-sm transition ${g === guideId ? "bg-white/12 text-paper ring-1 ring-white/20" : "text-paper/60 hover:text-paper"}`}>
                  <span className="relative size-8 overflow-hidden rounded-full bg-ink"><Image src={GUIDES[g].portrait} alt="" fill sizes="32px" className="object-cover object-top" /></span>
                  {GUIDES[g].name}
                </button>
              ))}
            </div>
          ) : (
            <div className="flex min-w-0 items-center gap-2.5">
              <span className="relative size-10 shrink-0 overflow-hidden rounded-full border border-white/15 bg-ink"><Image src={guide.portrait} alt="" fill sizes="40px" className="object-cover object-top" /></span>
              <span className="min-w-0">
                <span className="display block truncate text-lg font-light leading-tight">{guide.name}</span>
                <span className="block truncate text-xs text-paper/55">{guide.role}</span>
              </span>
            </div>
          )}
          <span className="ml-auto flex shrink-0 items-center gap-1.5 rounded-full bg-black/25 px-2.5 py-1 text-[11px] font-medium text-paper/80" aria-live="polite">
            <span className={`size-1.5 rounded-full ${busy || speaking || listening ? "animate-pulse" : ""}`} style={{ background: statusColor }} />
            <span className={world.guides.length > 1 ? "max-sm:sr-only" : ""}>{status}</span>
          </span>
          <button
            onClick={() => {
              setPrefs({ voice: !voiceOn });
              if (voiceOn) speaker.current?.stop();
            }}
            className="grid size-9 shrink-0 place-items-center rounded-full text-paper/70 transition hover:bg-white/10 hover:text-paper"
            aria-label={voiceOn ? "Mute the guide's voice" : "Turn the guide's voice on"}
            aria-pressed={!voiceOn}
          >
            {voiceOn ? <Volume2 className="size-4" /> : <VolumeX className="size-4" />}
          </button>
          {exploring && (
            <button onClick={() => setCollapsed((c) => !c)} className="grid size-9 shrink-0 place-items-center rounded-full text-paper/70 transition hover:bg-white/10" aria-label={collapsed ? "Show the full conversation" : "Show only the latest reply"} aria-expanded={!collapsed}>
              {collapsed ? <ChevronUp className="size-4" /> : <ChevronDown className="size-4" />}
            </button>
          )}
        </div>

        {engine.browser.loading && (
          <div className="border-b border-line px-4 py-2.5">
            <div className="flex items-center justify-between text-[11px] text-paper/60">
              <span>Preparing on-device AI — answering from verified notes meanwhile</span>
              <span className="tabular-nums">{Math.round(engine.browser.progress * 100)}%</span>
            </div>
            <div className="mt-1.5 h-1 overflow-hidden rounded-full bg-white/10"><div className="h-full rounded-full transition-all duration-500" style={{ width: `${Math.max(2, Math.round(engine.browser.progress * 100))}%`, background: world.accent }} /></div>
          </div>
        )}
        {engine.kind === "offline" && !engine.browser.loading && !engine.cloud.checking && (localStorage.getItem(ENGINE_KEY) ?? "") !== "offline" && (
          <button onClick={() => setSheet("engine")} className="border-b border-line px-4 py-2.5 text-left text-[12px] leading-relaxed text-paper/70 transition hover:bg-white/[0.04]">
            <span className="font-semibold text-glow">Knowledge mode.</span> Live AI isn&apos;t reachable right now, so answers come from verified notes. Tap for other options.
          </button>
        )}

        {/* transcript */}
        {collapsed ? (
          <div className="px-5 py-4" style={{ fontSize: "var(--chat-text)" }}>
            {interim ? (
              <p className="italic text-paper/60">{interim}…</p>
            ) : lastGuide ? (
              <p className="line-clamp-4 leading-relaxed text-paper/95">
                <span className="mr-1.5 text-xs font-semibold uppercase tracking-[0.14em]" style={{ color: world.accent }}>{GUIDES[lastGuide.guide ?? guideId].name}</span>
                {lastGuide.text || <span className="text-paper/50">is thinking…</span>}
              </p>
            ) : null}
          </div>
        ) : (
          <div ref={scroller} className="scrollbar-thin flex-1 space-y-5 overflow-y-auto px-5 py-5" style={{ fontSize: "var(--chat-text)" }}>
            {messages.map((m, i) =>
              m.role === "note" ? (
                <p key={m.id} className="text-center text-[10px] uppercase tracking-[0.2em] text-paper/40">{m.text}</p>
              ) : m.role === "user" ? (
                <div key={m.id} className="flex justify-end">
                  <p className="max-w-[88%] whitespace-pre-wrap rounded-2xl rounded-br-md bg-paper/95 px-4 py-2 leading-relaxed text-ink">{m.text}</p>
                </div>
              ) : (
                <motion.div key={m.id} initial={reduced ? false : { opacity: 0, y: 6 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.35, ease: EASE }} className="group">
                  <p className="mb-1 flex items-center gap-2 text-[11px] font-semibold uppercase tracking-[0.16em]" style={{ color: m.guide && m.guide !== guideId ? "rgb(237 232 222 / 0.55)" : world.accent }}>
                    {GUIDES[m.guide ?? guideId].name}
                    {m.source === "action" && <span className="rounded-full bg-white/10 px-1.5 py-px text-[9px] tracking-[0.12em] text-paper/60">ACTION</span>}
                  </p>
                  {m.text ? (
                    <p className={`whitespace-pre-wrap leading-relaxed ${i === messages.length - 1 ? "text-paper" : "text-paper/80"}`}>
                      {m.text}
                      {m.pending && <span className="ml-0.5 inline-block h-[1em] w-0.5 translate-y-0.5 animate-pulse" style={{ background: world.accent }} />}
                    </p>
                  ) : (
                    <span className="typing flex gap-1 py-2" aria-hidden>
                      <span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" /><span className="size-1.5 rounded-full bg-paper/70" />
                    </span>
                  )}
                  {!m.pending && m.text && (
                    <div className="mt-1 flex items-center gap-3 text-[11px] text-paper/40 opacity-0 transition focus-within:opacity-100 group-hover:opacity-100">
                      <button onClick={() => replay(m)} className="inline-flex min-h-7 items-center gap-1 rounded px-1 hover:text-paper/80" aria-label="Play this reply aloud"><Volume2 className="size-3" /> Play</button>
                      {m.ms != null && m.ms > 0 && <span>first words in {(m.ms / 1000).toFixed(1)}s</span>}
                    </div>
                  )}
                </motion.div>
              ),
            )}
            {interim && <p className="text-right italic text-paper/55">{interim}…</p>}
          </div>
        )}

        {showSuggestions && !collapsed && (
          <div className="no-scrollbar -mb-1 flex gap-2 overflow-x-auto px-4 pb-4 pt-1 lg:mb-0 lg:flex-wrap lg:overflow-visible lg:pb-3">
            <button onClick={() => setSheet({ journal: "list" })} className="inline-flex min-h-9 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-full border px-3.5 text-sm transition hover:bg-white/[0.08]" style={{ borderColor: `${world.accent}66`, color: world.accent }}>
              <Eye className="size-3.5" /> {world.exhibitLabel}
            </button>
            {world.suggestions.filter((s) => !messages.some((m) => m.role === "user" && m.text === s)).slice(0, 3).map((s) => (
              <button key={s} onClick={() => void ask(s)} className="min-h-9 shrink-0 whitespace-nowrap rounded-full border border-line lg:whitespace-normal lg:text-left bg-white/[0.04] px-3.5 text-sm text-paper/80 transition hover:border-white/25 hover:bg-white/[0.08] hover:text-paper">{s}</button>
            ))}
          </div>
        )}

        {/* composer */}
        <form
          onSubmit={(e) => {
            e.preventDefault();
            void ask(input);
          }}
          className="border-t border-line p-3"
        >
          <div className="flex items-end gap-2 rounded-2xl border border-line bg-black/30 p-1.5 transition focus-within:border-white/30">
            <button
              type="button"
              onClick={() => (listening ? void finishListening() : void startListening())}
              disabled={listening === "transcribing"}
              className={`relative grid size-11 shrink-0 place-items-center rounded-xl transition ${listening ? "bg-[#7cb8f2] text-ink" : "text-paper/75 hover:bg-white/5 hover:text-paper"}`}
              aria-label={listening ? "Stop listening" : `Speak to ${short(guide.name)}`}
              aria-pressed={Boolean(listening)}
            >
              {listening === "transcribing" ? <Loader2 className="size-5 animate-spin" /> : listening ? <Square className="size-4 fill-current" /> : <Mic className="size-5" />}
              {listening && listening !== "transcribing" && <span className="ring-pulse absolute inset-0 rounded-xl border-2 border-[#7cb8f2]" />}
            </button>
            <textarea
              ref={textarea}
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
              placeholder={listening ? "Listening…" : exploring && gazed ? `Ask about ${gazed}…` : `Ask ${short(guide.name)} anything…`}
              className="max-h-32 min-h-11 flex-1 resize-none bg-transparent px-1 py-3 outline-none placeholder:text-paper/40 focus-visible:outline-none [field-sizing:content]"
              style={{ fontSize: "var(--chat-text)" }}
              aria-label={`Message ${guide.name}`}
            />
            {busy || speaking ? (
              <button type="button" onClick={interrupt} className="grid size-11 shrink-0 place-items-center rounded-xl bg-white/10 text-paper transition hover:bg-white/15" aria-label="Stop">
                <Square className="size-4 fill-current" />
              </button>
            ) : (
              <button type="submit" disabled={!input.trim()} className="grid size-11 shrink-0 place-items-center rounded-xl bg-paper text-ink transition hover:bg-white disabled:opacity-30" aria-label="Send">
                <ArrowUp className="size-5" />
              </button>
            )}
          </div>
          <div className="mt-2 flex items-center justify-between gap-3 px-1 text-[10.5px] text-paper/45">
            <span>{guide.name} is a fictional AI guide and can make mistakes.</span>
            <button type="button" onClick={() => setSheet("help")} className="-my-1 inline-flex min-h-6 shrink-0 items-center gap-1 rounded px-1 hover:text-paper/80"><HelpCircle className="size-3" /> Controls</button>
          </div>
        </form>
      </section>

      {/* Screen readers hear each finished reply once, not every streamed word. */}
      <p className="sr-only" role="status" aria-live="polite">{announce}</p>

      <AnimatePresence>
        {notice && (
          <motion.div initial={{ opacity: 0, y: -10 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -10 }} className="hud fixed left-1/2 top-20 z-[80] max-w-[90vw] -translate-x-1/2 rounded-full px-5 py-2.5 text-sm shadow-2xl" role="alert">
            {notice}
          </motion.div>
        )}
        {sheet === "settings" && (
          <SettingsSheet
            engineTitle={engineTitle}
            engineDetail={engineDetail}
            voices={voices}
            onEngine={() => setSheet("engine")}
            onLoadVoices={() => void loadKokoro()}
            onHelp={() => setSheet("help")}
            onClose={() => setSheet(null)}
          />
        )}
        {sheet === "help" && <HelpSheet guideName={short(guide.name)} onClose={() => setSheet(null)} />}
        {sheet && typeof sheet === "object" && "journal" in sheet && (
          <JournalSheet world={world} guide={guide} found={found} journal={journal} initialView={sheet.journal} capture={capture} onAsk={lookAt} onClose={() => setSheet(null)} />
        )}
        {sheet && typeof sheet === "object" && "destination" in sheet && (
          <DestinationCard
            world={sheet.destination}
            guideName={short(guide.name)}
            onAsk={() => {
              const d = sheet.destination;
              setSheet(null);
              void ask(`Tell me about ${d.title.replace(/^The /, "the ")}.`, d.title);
            }}
            onClose={() => setSheet(null)}
          />
        )}
        {sheet === "engine" && (
          <EnginePanel
            state={engine}
            onClose={() => setSheet(null)}
            onSelect={(kind) => {
              localStorage.setItem(ENGINE_KEY, kind);
              setEngine((e) => ({ ...e, kind }));
              setSheet(null);
            }}
            onRetryDesktop={() => void connectDesktop(true).then((ok) => ok && localStorage.setItem(ENGINE_KEY, "desktop"))}
            onLoadBrowser={loadBrowser}
          />
        )}
        {navigating && (
          <motion.div className="fixed inset-0 z-[95]" initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 0.5 }} role="status" aria-live="assertive">
            <motion.div className="absolute inset-0" initial={{ scale: reduced ? 1 : 1.25, filter: reduced ? "none" : "blur(12px)" }} animate={{ scale: 1, filter: "blur(0px)" }} transition={{ duration: 0.9, ease: EASE }}>
              <Image src={navigating.scene} alt="" fill sizes="100vw" className="object-cover" />
            </motion.div>
            <div className="absolute inset-0 bg-ink/55" />
            <div className="absolute inset-0 grid place-items-center text-center">
              <div>
                <p className="text-xs font-semibold uppercase tracking-[0.3em]" style={{ color: navigating.accent }}>Travelling to</p>
                <p className="display mt-2 text-5xl font-light">{navigating.title}</p>
              </div>
            </div>
          </motion.div>
        )}
      </AnimatePresence>
    </main>
  );
}
