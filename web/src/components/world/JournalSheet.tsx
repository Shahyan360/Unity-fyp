"use client";

import Image from "next/image";
import Link from "next/link";
import { ArrowLeft, ArrowRight, Check, Copy, Download, Eye, Loader2, Share2, Sparkles, X } from "lucide-react";
import { useEffect, useState } from "react";
import { GUIDES, WORLDS, type Guide, type World } from "@/lib/content";
import type { JournalEntry } from "@/lib/journal";
import { makePostcard } from "@/lib/postcard";
import { QUIZZES, bestScore, saveScore } from "@/lib/quiz";
import { Sheet } from "./Sheet";

type View = "list" | "postcard" | "quiz";

export function JournalSheet({ world, guide, found, journal, initialView = "list", capture, onAsk, onClose }: {
  world: World;
  guide: Guide;
  found: string[];
  journal: Record<string, JournalEntry>;
  initialView?: View;
  capture: () => string | null;
  onAsk: (name: string) => void;
  onClose: () => void;
}) {
  const [view, setView] = useState<View>(initialView);
  const explored = world.exhibits.filter((e) => found.includes(e.name)).length;
  const isHub = world.id === "general_assistant";
  return (
    <Sheet
      title={view === "postcard" ? "Your postcard" : view === "quiz" ? "Quick check" : "Your journal"}
      kicker={`${world.kicker} · ${world.title}`}
      onClose={onClose}
      wide={view === "postcard"}
      footer={
        view === "list" ? (
          <div className="grid grid-cols-2 gap-2">
            <button onClick={() => setView("postcard")} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-full bg-paper px-4 text-sm font-semibold text-ink transition hover:bg-white">
              <Sparkles className="size-4" /> Make a postcard
            </button>
            <button onClick={() => setView("quiz")} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-full border border-line px-4 text-sm font-medium transition hover:bg-white/[0.06]">
              <Check className="size-4" /> Quick check
            </button>
          </div>
        ) : (
          <button onClick={() => setView("list")} className="inline-flex min-h-11 items-center gap-2 rounded-full px-2 text-sm text-paper/75 transition hover:text-paper">
            <ArrowLeft className="size-4" /> Back to journal
          </button>
        )
      }
    >
      {view === "list" && (
        <>
          <div className="flex items-center justify-between text-sm">
            <span className="text-paper/70">{explored} of {world.exhibits.length} {world.exhibitLabel.toLowerCase()} {isHub ? "visited" : "discovered"}</span>
            <span className="tabular-nums text-paper/50">{Math.round((explored / world.exhibits.length) * 100)}%</span>
          </div>
          <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-white/10" role="progressbar" aria-valuemin={0} aria-valuemax={world.exhibits.length} aria-valuenow={explored} aria-label={`${world.exhibitLabel} discovered`}>
            <div className="h-full rounded-full transition-all duration-700" style={{ width: `${(explored / world.exhibits.length) * 100}%`, background: world.accent }} />
          </div>
          <ul className="mt-5 space-y-2">
            {world.exhibits.map((exhibit) => {
              const entry = journal[exhibit.name];
              const seen = found.includes(exhibit.name);
              const destination = isHub ? WORLDS.find((w) => w.title === exhibit.name) : undefined;
              return (
                <li key={exhibit.name} className={`rounded-2xl border px-4 py-3 ${seen ? "border-white/15 bg-white/[0.04]" : "border-line"}`}>
                  <div className="flex items-start gap-3">
                    <span className="mt-1.5 size-2.5 shrink-0 rounded-full" style={{ background: seen ? (destination?.accent ?? world.accent) : "rgb(255 255 255 / 0.18)", boxShadow: seen ? `0 0 10px ${destination?.accent ?? world.accent}` : undefined }} aria-hidden />
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-semibold">{exhibit.name} <span className="sr-only">{seen ? "(discovered)" : "(not discovered yet)"}</span></p>
                      {entry ? (
                        <p className="mt-1 text-[13px] italic leading-relaxed text-paper/75">&ldquo;{entry.takeaway}&rdquo; <span className="not-italic text-paper/45">— {GUIDES[entry.guide]?.name ?? guide.name}</span></p>
                      ) : (
                        <p className="mt-0.5 text-xs leading-relaxed text-paper/55">{exhibit.detail}</p>
                      )}
                      <div className="mt-2 flex flex-wrap gap-2">
                        <button onClick={() => onAsk(exhibit.name)} className="inline-flex min-h-9 items-center gap-1.5 rounded-full border border-line px-3 text-xs font-medium text-paper/80 transition hover:bg-white/[0.07] hover:text-paper">
                          <Eye className="size-3.5" /> {destination ? `Ask ${guide.name} about it` : seen ? "Ask again" : `Ask ${guide.name.replace("Professor ", "")}`}
                        </button>
                        {destination && (
                          <Link href={`/world/${destination.slug}`} className="inline-flex min-h-9 items-center gap-1.5 rounded-full bg-paper px-3 text-xs font-semibold text-ink transition hover:bg-white">
                            Go to {destination.title.replace(/^The /, "the ")} <ArrowRight className="size-3.5" />
                          </Link>
                        )}
                      </div>
                    </div>
                  </div>
                </li>
              );
            })}
          </ul>
          <p className="mt-5 text-xs leading-relaxed text-paper/45">Your journal is kept in this browser. Takeaways are the guide&apos;s own words and can contain mistakes.</p>
        </>
      )}
      {view === "postcard" && <PostcardView world={world} guide={guide} found={explored} journal={journal} capture={capture} />}
      {view === "quiz" && <QuizView world={world} />}
    </Sheet>
  );
}

function PostcardView({ world, guide, found, journal, capture }: { world: World; guide: Guide; found: number; journal: Record<string, JournalEntry>; capture: () => string | null }) {
  const [url, setUrl] = useState<string | null>(null);
  const [blob, setBlob] = useState<Blob | null>(null);
  const [status, setStatus] = useState("Developing your postcard…");
  const [failed, setFailed] = useState(false);
  // Snapshot the inputs once, so the card isn't rebuilt on every render.
  const [inputs] = useState(() => ({ capture, world, guide, found, latest: Object.values(journal).sort((a, b) => b.at - a.at)[0] ?? null }));
  const latest = inputs.latest;
  const quote = latest?.takeaway ?? null;
  const file = `${world.slug}-postcard.png`;
  const link = typeof window !== "undefined" ? `${window.location.origin}/world/${world.slug}` : "";

  useEffect(() => {
    let objectUrl = "";
    let cancelled = false;
    const { capture, world, guide, found, latest } = inputs;
    const quote = latest?.takeaway ?? null;
    (async () => {
      try {
        const shot = capture() ?? world.scene;
        const image = await makePostcard({
          image: shot,
          kicker: world.kicker,
          title: world.title,
          accent: world.accent,
          quote,
          guideName: latest ? GUIDES[latest.guide]?.name ?? guide.name : guide.name,
          guideRole: latest ? GUIDES[latest.guide]?.role ?? guide.role : guide.role,
          portrait: latest ? GUIDES[latest.guide]?.portrait ?? guide.portrait : guide.portrait,
          found,
          total: world.exhibits.length,
          label: world.exhibitLabel,
          site: window.location.host,
        });
        if (cancelled) return;
        objectUrl = URL.createObjectURL(image);
        setBlob(image);
        setUrl(objectUrl);
        setStatus("Ready. Made on your device — nothing was uploaded.");
      } catch {
        if (cancelled) return;
        setFailed(true);
        setStatus("The postcard couldn't be made on this device.");
      }
    })();
    return () => {
      cancelled = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [inputs]);

  async function share() {
    if (!blob) return;
    const f = new File([blob], file, { type: "image/png" });
    const data: ShareData = { files: [f], title: `${world.title} · Lumen`, text: quote ? `“${quote}” — ${guide.name}` : `Exploring ${world.title} with ${guide.name}.` };
    try {
      if (navigator.canShare?.(data)) {
        await navigator.share(data);
        setStatus("Shared.");
      } else if (navigator.share) {
        await navigator.share({ title: data.title, text: data.text, url: link });
        setStatus("Shared a link. Download the image to attach it.");
      } else download();
    } catch (error) {
      if ((error as Error).name !== "AbortError") {
        setStatus("Sharing isn't available here — the image is downloading instead.");
        download();
      }
    }
  }

  function download() {
    if (!url) return;
    const a = document.createElement("a");
    a.href = url;
    a.download = file;
    a.click();
    setStatus("Saved to your downloads.");
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(link);
      setStatus("Link copied.");
    } catch {
      setStatus(`Copy this link: ${link}`);
    }
  }

  const canShareAtAll = typeof navigator !== "undefined" && typeof navigator.share === "function";
  return (
    <div>
      <div className="relative mx-auto aspect-[4/5] w-full max-w-[22rem] overflow-hidden rounded-2xl border border-white/10 bg-black/40 shadow-2xl">
        {url ? (
          // eslint-disable-next-line @next/next/no-img-element
          <img src={url} alt={`Postcard of ${world.title}${quote ? ` with ${guide.name}'s note: ${quote}` : ""}`} className="size-full object-cover" />
        ) : (
          <div className="grid size-full place-items-center text-sm text-paper/60">
            {failed ? <X className="size-6" /> : <Loader2 className="size-6 animate-spin" />}
          </div>
        )}
      </div>
      <p className="mt-3 text-center text-xs text-paper/60" role="status" aria-live="polite">{status}</p>
      <div className="mt-4 grid grid-cols-3 gap-2">
        <button onClick={share} disabled={!blob} className="inline-flex min-h-11 flex-col items-center justify-center gap-1 rounded-2xl bg-paper px-2 py-2 text-xs font-semibold text-ink transition hover:bg-white disabled:opacity-40">
          <Share2 className="size-4" /> {canShareAtAll ? "Share" : "Save"}
        </button>
        <button onClick={download} disabled={!url} className="inline-flex min-h-11 flex-col items-center justify-center gap-1 rounded-2xl border border-line px-2 py-2 text-xs font-medium transition hover:bg-white/[0.06] disabled:opacity-40">
          <Download className="size-4" /> Download
        </button>
        <button onClick={copy} className="inline-flex min-h-11 flex-col items-center justify-center gap-1 rounded-2xl border border-line px-2 py-2 text-xs font-medium transition hover:bg-white/[0.06]">
          <Copy className="size-4" /> Copy link
        </button>
      </div>
      {!quote && <p className="mt-4 text-xs leading-relaxed text-paper/50">Tip: ask your guide about a {world.exhibitLabel.toLowerCase().replace(/s$/, "")} first and their takeaway will appear on the card.</p>}
    </div>
  );
}

function QuizView({ world }: { world: World }) {
  const questions = QUIZZES[world.id];
  const [index, setIndex] = useState(0);
  const [picked, setPicked] = useState<number | null>(null);
  const [score, setScore] = useState(0);
  const [done, setDone] = useState(false);
  const [best, setBest] = useState<number | null>(() => bestScore(world.id));
  const q = questions[index];

  function choose(i: number) {
    if (picked !== null) return;
    setPicked(i);
    if (i === q.answer) setScore((s) => s + 1);
  }
  function next() {
    if (index + 1 < questions.length) {
      setIndex(index + 1);
      setPicked(null);
    } else {
      saveScore(world.id, score);
      setBest(bestScore(world.id));
      setDone(true);
    }
  }
  function restart() {
    setIndex(0);
    setPicked(null);
    setScore(0);
    setDone(false);
  }

  if (done)
    return (
      <div className="py-6 text-center" role="status" aria-live="polite">
        <p className="display text-6xl font-light" style={{ color: world.accent }}>{score}/{questions.length}</p>
        <p className="mt-3 text-paper/80">{score === questions.length ? "Perfect — you really took it in." : score >= 2 ? "Nicely done." : "A good start — ask your guide and try again."}</p>
        {best !== null && <p className="mt-1 text-xs text-paper/50">Best so far: {best}/{questions.length}</p>}
        <button onClick={restart} className="mt-6 inline-flex min-h-11 items-center gap-2 rounded-full border border-line px-5 text-sm font-medium transition hover:bg-white/[0.06]">Try again</button>
      </div>
    );

  return (
    <div>
      <p className="text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">Question {index + 1} of {questions.length}</p>
      <fieldset className="mt-3">
        <legend className="display text-xl font-light leading-snug">{q.q}</legend>
        <div className="mt-4 space-y-2" role="radiogroup">
          {q.options.map((option, i) => {
            const state = picked === null ? "idle" : i === q.answer ? "right" : i === picked ? "wrong" : "idle";
            return (
              <button
                key={option}
                role="radio"
                aria-checked={picked === i}
                disabled={picked !== null}
                onClick={() => choose(i)}
                className={`flex min-h-12 w-full items-center justify-between gap-3 rounded-2xl border px-4 py-3 text-left text-sm transition ${state === "right" ? "border-[#6fd3a0] bg-[#6fd3a0]/15" : state === "wrong" ? "border-[#f28b82] bg-[#f28b82]/10" : "border-line hover:bg-white/[0.05]"}`}
              >
                {option}
                {state === "right" && <span className="inline-flex items-center gap-1 text-xs font-semibold text-[#6fd3a0]"><Check className="size-4" /> Correct</span>}
                {state === "wrong" && <span className="inline-flex items-center gap-1 text-xs font-semibold text-[#f28b82]"><X className="size-4" /> Not quite</span>}
              </button>
            );
          })}
        </div>
      </fieldset>
      {picked !== null && (
        <div className="mt-4 rounded-2xl bg-white/[0.05] px-4 py-3 text-sm leading-relaxed text-paper/80" role="status" aria-live="polite">
          {q.why}
        </div>
      )}
      <div className="mt-5 flex justify-end">
        <button onClick={next} disabled={picked === null} className="inline-flex min-h-11 items-center gap-2 rounded-full bg-paper px-5 text-sm font-semibold text-ink transition hover:bg-white disabled:opacity-30">
          {index + 1 < questions.length ? "Next" : "See result"} <ArrowRight className="size-4" />
        </button>
      </div>
    </div>
  );
}

export function DestinationCard({ world, guideName, onAsk, onClose }: { world: World; guideName: string; onAsk: () => void; onClose: () => void }) {
  const guides = world.guides.map((g) => GUIDES[g]);
  return (
    <Sheet title={world.title} kicker={world.kicker} onClose={onClose}>
      <div className="relative aspect-video overflow-hidden rounded-2xl border border-line">
        <Image src={world.scene} alt="" fill sizes="27rem" className="object-cover" />
      </div>
      <p className="mt-4 text-[15px] leading-relaxed text-paper/80">{world.description}</p>
      <div className="mt-4 flex items-center gap-2">
        {guides.map((g) => (
          <span key={g.id} className="inline-flex items-center gap-2 rounded-full border border-line py-1 pl-1 pr-3 text-xs">
            <span className="relative size-7 overflow-hidden rounded-full bg-ink"><Image src={g.portrait} alt="" fill sizes="28px" className="object-cover object-top" /></span>
            {g.name}
          </span>
        ))}
      </div>
      <div className="mt-6 grid gap-2 sm:grid-cols-2">
        <Link href={`/world/${world.slug}`} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-full px-4 text-sm font-semibold text-ink transition hover:brightness-110" style={{ background: world.accent }}>
          Enter {world.title.replace(/^The /, "the ")} <ArrowRight className="size-4" />
        </Link>
        <button onClick={onAsk} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-full border border-line px-4 text-sm font-medium transition hover:bg-white/[0.06]">
          Ask {guideName} first
        </button>
      </div>
    </Sheet>
  );
}
