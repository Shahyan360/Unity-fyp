"use client";

import Image from "next/image";
import Link from "next/link";
import { motion } from "motion/react";
import { ArrowRight, Cpu, Download, Globe2, Lock, MessageCircle, Mic, Sparkles, Trophy } from "lucide-react";
import { GUIDES, WORLDS, type GuideId } from "@/lib/content";
import { HeroConversation } from "./HeroConversation";
import { Pill } from "@/components/Brand";

const reveal = {
  initial: { opacity: 0, y: 28 },
  whileInView: { opacity: 1, y: 0 },
  viewport: { once: true, margin: "-80px" },
  transition: { duration: 0.8, ease: [0.22, 1, 0.36, 1] as const },
};

export function Hero() {
  return (
    <section className="relative isolate flex min-h-[100svh] items-center overflow-hidden pt-28 pb-16">
      <div className="absolute inset-0 -z-20">
        <Image src="/media/scene-forum.webp" alt="" fill priority sizes="100vw" className="kenburns object-cover opacity-45" />
        <div className="absolute inset-0 bg-[radial-gradient(ellipse_at_70%_40%,transparent_0%,rgba(7,9,12,0.55)_45%,#07090c_85%)]" />
        <div className="absolute inset-0 bg-gradient-to-b from-ink/70 via-transparent to-ink" />
      </div>
      <div className="absolute -left-40 top-20 -z-10 size-[520px] rounded-full bg-[#f2a65a]/15 blur-[120px]" />
      <div className="absolute -right-20 bottom-0 -z-10 size-[460px] rounded-full bg-[#7cb8f2]/10 blur-[120px]" />

      <div className="mx-auto grid w-full max-w-7xl items-center gap-14 px-6 lg:grid-cols-[1.15fr_0.85fr]">
        <div>
          <motion.div initial={{ opacity: 0, y: 14 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.7 }}>
            <Pill>
              <Sparkles className="size-3.5 text-glow" /> Embodied AI · Live in your browser, nothing to install
            </Pill>
          </motion.div>
          <motion.h1
            initial={{ opacity: 0, y: 24 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 1, delay: 0.1, ease: [0.22, 1, 0.36, 1] }}
            className="display text-balance mt-7 text-5xl font-light leading-[1.02] sm:text-6xl lg:text-[5.4rem]"
          >
            Step inside history. <span className="shimmer italic">Ask it anything.</span>
          </motion.h1>
          <motion.p
            initial={{ opacity: 0, y: 20 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.9, delay: 0.25 }}
            className="text-pretty mt-7 max-w-xl text-lg leading-relaxed text-paper/70"
          >
            Lumen is a 3D learning world where AI guides walk, talk and explore beside you — from the Roman Forum to a
            science classroom. Speak naturally, look closer, and learn at your own pace.
          </motion.p>
          <motion.div initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.8, delay: 0.4 }} className="mt-10 flex flex-wrap items-center gap-3">
            <Link
              href="/signup"
              className="group inline-flex items-center gap-2 rounded-full bg-paper px-7 py-4 font-semibold text-ink shadow-[0_0_50px_-8px_rgba(242,194,107,0.7)] transition hover:bg-white"
            >
              Start exploring free <ArrowRight className="size-4 transition group-hover:translate-x-1" />
            </Link>
            <Link href="/download" className="glass inline-flex items-center gap-2 rounded-full px-6 py-4 font-medium text-paper/90 transition hover:bg-white/10">
              <Download className="size-4" /> Desktop app
            </Link>
          </motion.div>
          <motion.dl initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 1, delay: 0.7 }} className="mt-14 grid max-w-lg grid-cols-3 gap-6">
            {[
              ["6", "AI guides with their own voices"],
              ["4", "worlds to explore"],
              ["0", "downloads to start"],
            ].map(([n, label]) => (
              <div key={label}>
                <dt className="display text-4xl font-light text-paper">{n}</dt>
                <dd className="mt-1 text-xs leading-snug text-mute">{label}</dd>
              </div>
            ))}
          </motion.dl>
        </div>
        <motion.div initial={{ opacity: 0, scale: 0.96, y: 20 }} animate={{ opacity: 1, scale: 1, y: 0 }} transition={{ duration: 1.1, delay: 0.35, ease: [0.22, 1, 0.36, 1] }} className="flex justify-center lg:justify-end">
          <HeroConversation />
        </motion.div>
      </div>
      <a href="#worlds" className="absolute bottom-6 left-1/2 hidden -translate-x-1/2 flex-col items-center gap-2 text-[11px] uppercase tracking-[0.25em] text-mute md:flex">
        Explore
        <span className="h-10 w-px animate-pulse bg-gradient-to-b from-paper/60 to-transparent" />
      </a>
    </section>
  );
}

function Avatar({ id, size = 36 }: { id: GuideId; size?: number }) {
  const g = GUIDES[id];
  return (
    <span className="relative inline-block overflow-hidden rounded-full ring-2 ring-ink" style={{ width: size, height: size }}>
      <Image src={g.portrait} alt={g.name} fill sizes={`${size}px`} className="object-cover object-[50%_28%] scale-150" />
    </span>
  );
}

export function Worlds() {
  return (
    <section id="worlds" className="relative mx-auto max-w-7xl scroll-mt-24 px-6 py-28">
      <motion.div {...reveal} className="max-w-2xl">
        <p className="text-sm font-medium uppercase tracking-[0.2em] text-glow">Four worlds</p>
        <h2 className="display text-balance mt-4 text-4xl font-light sm:text-5xl">Every place has a guide, and every guide has a story.</h2>
        <p className="mt-5 text-lg text-paper/65">Walk in, look around and ask whatever comes to mind. Guides know their world — and they tell you when evidence ends and imagination begins.</p>
      </motion.div>
      <div className="mt-16 grid gap-6 md:grid-cols-2">
        {WORLDS.map((world, i) => (
          <motion.div key={world.id} {...reveal} transition={{ ...reveal.transition, delay: i * 0.08 }}>
            <Link href={`/world/${world.slug}`} className="group relative block overflow-hidden rounded-[28px] border border-line bg-ink-2">
              <div className="relative aspect-[16/10] overflow-hidden">
                <Image src={world.image} alt={`${world.title} in Lumen`} fill sizes="(min-width: 768px) 50vw, 100vw" className="object-cover transition duration-[1.4s] ease-out group-hover:scale-[1.06]" />
                <div className="absolute inset-0 bg-gradient-to-t from-ink via-ink/30 to-transparent" />
                <div className="absolute inset-x-0 top-0 h-1 opacity-80" style={{ background: world.accent }} />
              </div>
              <div className="absolute inset-x-0 bottom-0 p-7">
                <div className="flex items-end justify-between gap-6">
                  <div>
                    <p className="text-xs font-semibold uppercase tracking-[0.22em]" style={{ color: world.accent }}>{world.kicker}</p>
                    <h3 className="display mt-2 text-3xl font-light">{world.title}</h3>
                    <p className="mt-2 max-w-md text-sm leading-relaxed text-paper/70">{world.tagline}</p>
                  </div>
                  <div className="flex shrink-0 -space-x-3">
                    {world.guides.map((g) => <Avatar key={g} id={g} size={44} />)}
                  </div>
                </div>
                <span className="mt-5 inline-flex items-center gap-2 text-sm font-medium text-paper/80 transition group-hover:gap-3 group-hover:text-paper">
                  Enter {world.title.replace(/^The /, "the ")} <ArrowRight className="size-4" />
                </span>
              </div>
            </Link>
          </motion.div>
        ))}
      </div>
    </section>
  );
}

export function Guides() {
  const order: GuideId[] = ["kai", "aurelius", "lucius", "orion", "theo", "maya"];
  return (
    <section id="guides" className="relative scroll-mt-24 overflow-hidden py-28">
      <div className="absolute inset-x-0 top-1/2 -z-10 h-[420px] -translate-y-1/2 bg-[radial-gradient(ellipse,rgba(242,194,107,0.08),transparent_70%)]" />
      <div className="mx-auto max-w-7xl px-6">
        <motion.div {...reveal} className="flex flex-wrap items-end justify-between gap-6">
          <div className="max-w-2xl">
            <p className="text-sm font-medium uppercase tracking-[0.2em] text-glow">Meet the guides</p>
            <h2 className="display text-balance mt-4 text-4xl font-light sm:text-5xl">Characters with presence, patience and a voice of their own.</h2>
          </div>
          <p className="max-w-sm text-paper/60">Each guide has a distinct personality and a natural neural voice. They look at you, gesture while they speak, and follow you through their world.</p>
        </motion.div>
        <div className="mt-14 grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-6">
          {order.map((id, i) => {
            const g = GUIDES[id];
            return (
              <motion.article key={id} {...reveal} transition={{ ...reveal.transition, delay: i * 0.06 }} className="group relative overflow-hidden rounded-3xl border border-line bg-ink-2">
                <div className="relative aspect-[3/4] overflow-hidden">
                  <Image src={g.portrait} alt={`${g.name}, ${g.role}`} fill sizes="(min-width: 1024px) 16vw, (min-width: 640px) 33vw, 50vw" className="object-cover object-top transition duration-700 group-hover:scale-105" />
                  <div className="absolute inset-0 bg-gradient-to-t from-ink via-ink/10 to-transparent" />
                </div>
                <div className="absolute inset-x-0 bottom-0 p-4">
                  <h3 className="font-semibold">{g.name}</h3>
                  <p className="text-xs text-mute">{g.role}</p>
                  <p className="mt-0 max-h-0 overflow-hidden text-xs leading-relaxed text-paper/75 opacity-0 transition-all duration-500 group-hover:mt-3 group-hover:max-h-40 group-hover:opacity-100">
                    “{g.greeting}”
                  </p>
                </div>
              </motion.article>
            );
          })}
        </div>
      </div>
    </section>
  );
}

export function HowItWorks() {
  const steps = [
    { icon: Globe2, title: "Choose a world", body: "Start in the courtyard with Kai, or step straight into Rome, the museum, the classroom or the café." },
    { icon: Mic, title: "Talk naturally", body: "Ask out loud or type. Answers stream in as they're generated and are spoken in the guide's own voice." },
    { icon: MessageCircle, title: "Look a little closer", body: "Point at an exhibit, a planet or a market stall and ask what it is. Guides ground answers in verified notes." },
    { icon: Trophy, title: "Keep your progress", body: "Your account remembers the worlds you've visited, conversations you've had and discoveries you've made." },
  ];
  return (
    <section id="how" className="mx-auto max-w-7xl scroll-mt-24 px-6 py-28">
      <motion.div {...reveal} className="max-w-2xl">
        <p className="text-sm font-medium uppercase tracking-[0.2em] text-glow">How it works</p>
        <h2 className="display text-balance mt-4 text-4xl font-light sm:text-5xl">Learning that feels like a conversation, not a lecture.</h2>
      </motion.div>
      <div className="mt-14 grid gap-5 md:grid-cols-2 lg:grid-cols-4">
        {steps.map((s, i) => (
          <motion.div key={s.title} {...reveal} transition={{ ...reveal.transition, delay: i * 0.08 }} className="glass rounded-3xl p-7">
            <div className="flex items-center justify-between">
              <span className="grid size-11 place-items-center rounded-2xl bg-glow/10 text-glow"><s.icon className="size-5" /></span>
              <span className="display text-3xl font-light text-paper/20">0{i + 1}</span>
            </div>
            <h3 className="mt-6 text-lg font-semibold">{s.title}</h3>
            <p className="mt-2 text-sm leading-relaxed text-paper/65">{s.body}</p>
          </motion.div>
        ))}
      </div>
    </section>
  );
}

export function Private() {
  return (
    <section id="private" className="relative scroll-mt-24 py-28">
      <div className="mx-auto grid max-w-7xl items-center gap-14 px-6 lg:grid-cols-2">
        <motion.div {...reveal}>
          <p className="text-sm font-medium uppercase tracking-[0.2em] text-glow">Open models, your choice</p>
          <h2 className="display text-balance mt-4 text-4xl font-light sm:text-5xl">Instant by default. Private when you want it.</h2>
          <p className="mt-6 text-lg leading-relaxed text-paper/65">
            Guides answer with open-weight language models. Live AI streams replies from a hosted model within a few seconds on any device; on-device AI
            and the desktop app run the same family of models entirely on your own computer.
          </p>
          <ul className="mt-8 space-y-4">
            {[
              [Cpu, "Open language models", "Gemma 4 hosted for instant answers, or Qwen 3.5 on your own GPU — offline once downloaded."],
              [Lock, "Accounts you control", "Only your name, email and progress are stored. Passwords are salted and hashed; you can delete everything at any time."],
              [Sparkles, "Grounded answers", "Guides draw on curated, verified notes for each world and say so when the evidence is uncertain."],
            ].map(([Icon, title, body]) => {
              const I = Icon as typeof Cpu;
              return (
                <li key={title as string} className="flex gap-4">
                  <span className="mt-0.5 grid size-10 shrink-0 place-items-center rounded-xl border border-line bg-white/5"><I className="size-4.5 text-glow" /></span>
                  <div>
                    <p className="font-semibold">{title as string}</p>
                    <p className="mt-1 text-sm leading-relaxed text-paper/60">{body as string}</p>
                  </div>
                </li>
              );
            })}
          </ul>
        </motion.div>
        <motion.div {...reveal} className="relative">
          <div className="absolute -inset-8 -z-10 rounded-[40px] bg-[radial-gradient(circle_at_30%_30%,rgba(124,184,242,0.18),transparent_60%)] blur-2xl" />
          <div className="relative overflow-hidden rounded-[32px] border border-line">
            <Image src="/media/scene-earth.webp" alt="Professor Theo beside a 3D Earth model in the Lumen classroom" width={1600} height={900} className="w-full" />
            <div className="absolute inset-x-4 bottom-4 glass flex items-center gap-3 rounded-2xl px-4 py-3">
              <span className="relative size-10 overflow-hidden rounded-xl"><Image src={GUIDES.theo.portrait} alt="" fill sizes="40px" className="object-cover object-top" /></span>
              <div className="min-w-0">
                <p className="text-sm font-semibold">Professor Theo</p>
                <p className="truncate text-xs text-paper/65">“Light from the Sun takes about eight minutes to reach this model&rsquo;s real counterpart.”</p>
              </div>
            </div>
          </div>
        </motion.div>
      </div>
    </section>
  );
}

export function DesktopCta() {
  return (
    <section className="mx-auto max-w-7xl px-6 pb-28">
      <motion.div {...reveal} className="relative overflow-hidden rounded-[36px] border border-line">
        <Image src="/media/scene-arena.webp" alt="" fill sizes="100vw" className="object-cover opacity-40" />
        <div className="absolute inset-0 bg-gradient-to-r from-ink via-ink/85 to-ink/30" />
        <div className="relative max-w-2xl p-10 sm:p-16">
          <h2 className="display text-balance text-4xl font-light sm:text-5xl">Walk the worlds in full 3D.</h2>
          <p className="mt-5 text-lg text-paper/70">
            The Lumen desktop app puts you inside each world: walk the Forum, watch the arena, inspect exhibits up close and talk to guides who follow you around.
          </p>
          <div className="mt-9 flex flex-wrap gap-3">
            <Link href="/download" className="inline-flex items-center gap-2 rounded-full bg-paper px-7 py-4 font-semibold text-ink transition hover:bg-white">
              <Download className="size-4" /> Get the desktop app
            </Link>
            <Link href="/signup" className="glass inline-flex items-center gap-2 rounded-full px-6 py-4 font-medium transition hover:bg-white/10">
              Try it in your browser <ArrowRight className="size-4" />
            </Link>
          </div>
          <p className="mt-6 text-xs text-mute">Windows 10/11 · NVIDIA or modern integrated GPU · 8 GB RAM (16 GB recommended)</p>
        </div>
      </motion.div>
    </section>
  );
}
