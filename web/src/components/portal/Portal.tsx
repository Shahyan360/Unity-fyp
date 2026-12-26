"use client";

import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AnimatePresence, motion } from "motion/react";
import { ArrowRight, History, MessageCircle, Play, Square, UserRound } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { GUIDES, HUB, WORLDS, worldBySlug, type World } from "@/lib/content";
import { Logo } from "@/components/Brand";
import { GuideAvatar } from "@/components/guide/GuideAvatar";
import { sentences, Speaker } from "@/lib/engine/voice";
import { loadKokoro, shouldAutoLoadVoices } from "@/lib/engine/kokoro";
import { foundCount, lastVisit } from "@/lib/journal";
import { applyPrefs } from "@/lib/prefs";
import { useHydrated } from "@/lib/use-hydrated";

type Props = { name: string | null };

const EASE = [0.22, 1, 0.36, 1] as const;

/* Positions of the four portals around Kai on large screens: outer arches are nearer (larger). */
const PLACES = [
  { side: "left", style: { left: "3.5%", bottom: "13%" }, size: "h-[52svh] w-[min(15vw,15rem)]", delay: 0.35 },
  { side: "left", style: { left: "19%", bottom: "21%" }, size: "h-[35svh] w-[min(11vw,11rem)]", delay: 0.5 },
  { side: "right", style: { right: "19%", bottom: "21%" }, size: "h-[35svh] w-[min(11vw,11rem)]", delay: 0.5 },
  { side: "right", style: { right: "3.5%", bottom: "13%" }, size: "h-[52svh] w-[min(15vw,15rem)]", delay: 0.35 },
] as const;

const guideNames = (w: World) => w.guides.map((g) => GUIDES[g].name).join(" & ");
const line = (w: World) => `${w.title}. ${w.tagline} ${guideNames(w)} will meet you there.`;

export function Portal({ name }: Props) {
  const router = useRouter();
  const hydrated = useHydrated();
  const [hover, setHover] = useState<World | null>(null);
  const [entering, setEntering] = useState<World | null>(null);
  const [speaking, setSpeaking] = useState(false);
  const speaker = useRef<Speaker | null>(null);
  const kai = GUIDES.kai;
  const first = name?.split(" ")[0];
  const greeting = first ? `Welcome back, ${first}. Where shall we go today? Step through any portal, or just talk to me.` : kai.greeting;

  useEffect(() => {
    applyPrefs();
    speaker.current = new Speaker(() => "kokoro", setSpeaking);
    // Warm up studio voices on the first interaction, where the connection allows it.
    const warm = () => {
      if (shouldAutoLoadVoices()) void loadKokoro();
    };
    window.addEventListener("pointerdown", warm, { once: true });
    return () => {
      window.removeEventListener("pointerdown", warm);
      speaker.current?.stop();
    };
  }, []);

  const level = useCallback(() => speaker.current?.level ?? 0, []);

  function hearKai() {
    if (speaking) return speaker.current?.stop();
    sentences(hover ? line(hover) : greeting).forEach((s) => speaker.current?.say(s, "kai"));
  }

  function enter(world: World) {
    if (entering) return;
    speaker.current?.stop();
    setEntering(world);
    router.prefetch(`/world/${world.slug}`);
    setTimeout(() => router.push(`/world/${world.slug}`), 750);
  }

  const bubble = hover ? line(hover) : greeting;
  const last = hydrated ? lastVisit() : null;
  const resume = last ? worldBySlug(last.slug) : undefined;

  return (
    <main className="relative isolate h-svh min-h-[640px] overflow-hidden bg-ink text-paper">
      {/* ------------------------------------------------ atmosphere -- */}
      <div className="absolute inset-0 -z-30 bg-[radial-gradient(120%_80%_at_50%_110%,#2a1a0e_0%,#0b0d12_55%,#07090c_100%)]" />
      <div className="stars absolute inset-0 -z-20 opacity-70" />
      <div className="aurora absolute -inset-[10%] -z-20" />
      <AnimatePresence>
        {hover && (
          <motion.div key={hover.id} initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} transition={{ duration: 0.6 }} className="absolute inset-0 -z-10">
            <Image src={hover.scene} alt="" fill sizes="100vw" className="object-cover opacity-25 blur-md" />
            <div className="absolute inset-0" style={{ background: `radial-gradient(60% 60% at 50% 60%, ${hover.accent}22, transparent 70%)` }} />
          </motion.div>
        )}
      </AnimatePresence>
      <div className="vignette pointer-events-none absolute inset-0 -z-10" />

      {/* ---------------------------------------------------- top bar -- */}
      <header className="absolute inset-x-0 top-0 z-30 flex items-center justify-between px-5 py-4 sm:px-8 sm:py-6">
        <Logo />
        <nav className="flex items-center gap-2 text-sm">
          <Link href="/about" className="hidden rounded-full px-4 py-2 text-paper/70 transition hover:text-paper sm:inline-flex">About</Link>
          {name ? (
            <Link href="/app" className="glass inline-flex items-center gap-2 rounded-full py-1.5 pl-1.5 pr-4 transition hover:bg-white/10">
              <span className="grid size-7 place-items-center rounded-full bg-glow/90 text-xs font-bold text-ink">{name[0]?.toUpperCase()}</span>
              {first}
            </Link>
          ) : (
            <Link href="/login" className="glass inline-flex items-center gap-2 rounded-full px-4 py-2 transition hover:bg-white/10">
              <UserRound className="size-4" /> Sign in
            </Link>
          )}
        </nav>
      </header>

      {/* -------------------------------------------------- headline -- */}
      <motion.div initial={{ opacity: 0, y: 14 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.9, ease: EASE }} className="absolute inset-x-0 top-[11%] z-20 px-6 text-center lg:top-[8%]">
        <p className="text-[11px] font-semibold uppercase tracking-[0.32em] text-glow/90">The Courtyard</p>
        <h1 className="display mx-auto mt-3 max-w-3xl text-balance text-4xl font-light leading-[1.05] sm:text-5xl lg:text-6xl">
          Step inside. <span className="shimmer">Ask it anything.</span>
        </h1>
      </motion.div>

      {/* ------------------------------------------------- Kai stage -- */}
      <div className="absolute inset-x-0 bottom-[33%] z-10 mx-auto h-[38svh] w-[min(80vw,26rem)] lg:bottom-0 lg:h-[72svh] lg:w-[min(36vw,34rem)]">
        <div className="platform absolute -bottom-6 left-1/2 h-24 w-[130%] -translate-x-1/2 lg:bottom-[2%]" />
        <div className="platform-ring absolute bottom-0 left-1/2 hidden h-16 w-[85%] -translate-x-1/2 rounded-[50%] lg:bottom-[5%] lg:block" />
        <div className="motes pointer-events-none absolute inset-x-0 bottom-0 h-full overflow-visible" aria-hidden>
          {Array.from({ length: 14 }).map((_, i) => (
            <span key={i} style={{ left: `${8 + ((i * 53) % 84)}%`, animationDelay: `${(i * 0.7) % 9}s`, animationDuration: `${7 + (i % 5)}s` }} />
          ))}
        </div>
        <motion.div initial={{ opacity: 0, y: 30 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 1.1, ease: EASE, delay: 0.15 }} className="absolute inset-0">
          {hydrated && <GuideAvatar guide="kai" level={level} framing="half" yaw={-0.08} priority className="size-full" />}
        </motion.div>

        {/* speech bubble */}
        <motion.div initial={{ opacity: 0, scale: 0.94 }} animate={{ opacity: 1, scale: 1 }} transition={{ delay: 0.9, duration: 0.6, ease: EASE }} className="absolute -top-16 left-[64%] hidden w-64 lg:block">
          <div className="glass relative rounded-2xl rounded-bl-md px-4 py-3 shadow-2xl shadow-black/40">
            <p className="text-[11px] font-semibold uppercase tracking-[0.18em] text-glow">Kai · your guide</p>
            <motion.p key={bubble} initial={{ opacity: 0.2, y: 3 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.3 }} className="mt-1.5 text-sm leading-relaxed text-paper/90">
              {bubble}
            </motion.p>
            <button onClick={hearKai} className="mt-2.5 inline-flex items-center gap-1.5 rounded-full bg-white/10 px-3 py-1 text-xs font-medium transition hover:bg-white/15">
              {speaking ? <Square className="size-3 fill-current" /> : <Play className="size-3 fill-current" />} {speaking ? "Stop" : "Hear Kai"}
            </button>
          </div>
        </motion.div>
      </div>

      {/* --------------------------------------------- portals (lg+) -- */}
      <div className="absolute inset-0 z-20 hidden lg:block">
        {WORLDS.map((world, i) => {
          const place = PLACES[i];
          return (
            <motion.button
              key={world.id}
              initial={{ opacity: 0, y: 40, scale: 0.92 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              transition={{ duration: 1, ease: EASE, delay: place.delay }}
              onMouseEnter={() => setHover(world)}
              onMouseLeave={() => setHover(null)}
              onFocus={() => setHover(world)}
              onBlur={() => setHover(null)}
              onClick={() => enter(world)}
              className={`group absolute ${place.size} ${i % 2 ? "float-slower" : "float-slow"} text-left outline-none`}
              style={{ ...place.style, ["--accent" as string]: world.accent }}
              aria-label={`Enter ${world.title} with ${guideNames(world)}`}
            >
              <PortalArch world={world} found={hydrated ? foundCount(world.id) : 0} />
            </motion.button>
          );
        })}
      </div>

      {/* ------------------------------------------- portals (mobile) -- */}
      <div className="absolute inset-x-0 bottom-0 z-20 grid grid-cols-4 gap-2.5 px-4 pb-24 sm:gap-4 sm:px-8 lg:hidden">
        {WORLDS.map((world, i) => (
          <motion.button key={world.id} initial={{ opacity: 0, y: 30 }} animate={{ opacity: 1, y: 0 }} transition={{ delay: 0.3 + i * 0.08, duration: 0.8, ease: EASE }} onClick={() => enter(world)} className="group h-[26svh] min-h-40 text-left" style={{ ["--accent" as string]: world.accent }} aria-label={`Enter ${world.title}`}>
            <PortalArch world={world} compact />
          </motion.button>
        ))}
      </div>

      {/* ---------------------------------------------- bottom dock -- */}
      <motion.div initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} transition={{ delay: 1.1, duration: 0.8, ease: EASE }} className="absolute inset-x-0 bottom-5 z-30 flex flex-col items-center gap-2.5 px-4 lg:bottom-7">
        <div className="flex items-center gap-2">
          <Link href={`/world/${HUB.slug}`} className="inline-flex min-h-11 items-center gap-2 rounded-full bg-paper px-5 py-3 text-sm font-semibold text-ink shadow-[0_10px_40px_-10px_rgba(242,194,107,0.6)] transition hover:bg-white">
            <MessageCircle className="size-4" /> Talk to Kai
          </Link>
          {resume && resume.id !== HUB.id && (
            <button onClick={() => enter(resume)} className="glass inline-flex min-h-11 items-center gap-2 rounded-full px-4 py-3 text-sm transition hover:bg-white/10">
              <History className="size-4" style={{ color: resume.accent }} /> Continue in {resume.title.replace(/^The /, "the ")}
            </button>
          )}
          <button onClick={hearKai} className="glass inline-flex items-center gap-2 rounded-full px-4 py-3 text-sm transition hover:bg-white/10 lg:hidden">
            {speaking ? <Square className="size-3.5 fill-current" /> : <Play className="size-3.5 fill-current" />} Hear Kai
          </button>
        </div>
        <p className="hidden text-xs text-paper/55 lg:block">Choose a portal to step inside · free in your browser, nothing to install</p>
      </motion.div>

      {/* --------------------------------------------- enter transition -- */}
      <AnimatePresence>
        {entering && (
          <motion.div className="fixed inset-0 z-[90]" initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 0.45 }}>
            <motion.div className="absolute inset-0" initial={{ scale: 1.35, filter: "blur(12px)" }} animate={{ scale: 1, filter: "blur(0px)" }} transition={{ duration: 0.8, ease: EASE }}>
              <Image src={entering.scene} alt="" fill sizes="100vw" className="object-cover" />
            </motion.div>
            <div className="absolute inset-0 bg-ink/55" />
            <motion.div className="absolute inset-0" initial={{ opacity: 0.9 }} animate={{ opacity: 0 }} transition={{ duration: 0.7 }} style={{ background: `radial-gradient(circle at 50% 55%, #fff, ${entering.accent} 30%, transparent 70%)` }} />
            <div className="absolute inset-0 grid place-items-center text-center">
              <motion.div initial={{ opacity: 0, y: 12 }} animate={{ opacity: 1, y: 0 }} transition={{ delay: 0.2, duration: 0.6 }}>
                <p className="text-xs font-semibold uppercase tracking-[0.3em]" style={{ color: entering.accent }}>{entering.kicker}</p>
                <p className="display mt-2 text-5xl font-light">{entering.title}</p>
              </motion.div>
            </div>
          </motion.div>
        )}
      </AnimatePresence>
    </main>
  );
}

function PortalArch({ world, compact = false, found = 0 }: { world: World; compact?: boolean; found?: number }) {
  return (
    <span className="relative flex size-full flex-col">
      <span className="relative flex-1">
        {/* glowing rim */}
        <span className="portal-rim absolute -inset-[2px] rounded-t-full rounded-b-2xl opacity-60 transition duration-500 group-hover:opacity-100 group-focus-visible:opacity-100" />
        <span className="absolute -inset-6 rounded-t-full opacity-0 blur-2xl transition duration-500 group-hover:opacity-70" style={{ background: world.accent }} />
        <span className="absolute inset-0 overflow-hidden rounded-t-full rounded-b-2xl bg-ink">
          <Image src={world.scene} alt="" fill sizes="(max-width: 1024px) 50vw, 40vw" className="object-cover transition duration-[1.2s] ease-out group-hover:scale-110" />
          <span className="portal-swirl absolute -inset-1/2 opacity-30 transition group-hover:opacity-60" />
          <span className="absolute inset-0 bg-gradient-to-t from-ink via-ink/20 to-transparent" />
          <span className="absolute inset-x-0 top-0 h-1/3 bg-gradient-to-b from-white/10 to-transparent" />
        </span>
        {!compact && (
          <span className="absolute inset-x-0 bottom-4 flex justify-center opacity-0 transition duration-300 group-hover:opacity-100">
            <span className="inline-flex items-center gap-1.5 rounded-full bg-paper px-3 py-1 text-xs font-semibold text-ink">Enter <ArrowRight className="size-3" /></span>
          </span>
        )}
      </span>
      <span className={`block text-center ${compact ? "mt-1.5" : "mt-3"}`}>
        {!compact && <span className="block text-[10px] font-semibold uppercase tracking-[0.24em]" style={{ color: world.accent }}>{world.kicker}</span>}
        <span className={`display block font-light leading-tight ${compact ? "text-sm" : "mt-0.5 text-xl"}`}>{world.title.replace(/^The /, "")}</span>
        {!compact && <span className="mt-0.5 block text-xs text-paper/60">with {guideNames(world)}</span>}
        {!compact && found > 0 && (
          <span className="mt-1.5 inline-flex items-center gap-1.5 rounded-full bg-white/10 px-2 py-0.5 text-[10px] font-semibold text-paper/80">
            <span className="size-1.5 rounded-full" style={{ background: world.accent }} /> {Math.min(found, world.exhibits.length)}/{world.exhibits.length} {world.exhibitLabel.toLowerCase()}
          </span>
        )}
      </span>
    </span>
  );
}
