"use client";

import Image from "next/image";
import { AnimatePresence, motion } from "motion/react";
import { useEffect, useState } from "react";
import { GUIDES, type GuideId } from "@/lib/content";
import { LiveDot } from "@/components/Brand";

const exchanges: { guide: GuideId; world: string; accent: string; question: string; answer: string }[] = [
  {
    guide: "aurelius", world: "Ancient Rome", accent: "#f2a65a",
    question: "What did Romans eat for breakfast?",
    answer: "Something light — bread, cheese, olives or fruit. We called it ientaculum. The real feast, the cena, came in the late afternoon.",
  },
  {
    guide: "orion", world: "The Museum", accent: "#c3a6f5",
    question: "Why does the Rosetta Stone matter?",
    answer: "It repeats one decree from 196 BCE in hieroglyphic, Demotic and Greek. Scholars could read the Greek, and that unlocked the hieroglyphs.",
  },
  {
    guide: "theo", world: "The Classroom", accent: "#7cb8f2",
    question: "Is mass the same as weight?",
    answer: "Not quite. Mass is how much matter you have; weight is gravity pulling on it. On the Moon you'd weigh a sixth as much — same mass.",
  },
  {
    guide: "maya", world: "The Café", accent: "#6fd3a0",
    question: "I get nervous ordering in English.",
    answer: "That's really common. Try one short line first: “Could I have a karak chai, please?” We can practise it together as many times as you like.",
  },
];

export function HeroConversation() {
  const [index, setIndex] = useState(0);
  const [typed, setTyped] = useState(0);
  const [phase, setPhase] = useState<"asking" | "thinking" | "answering">("asking");
  const current = exchanges[index];
  const guide = GUIDES[current.guide];

  useEffect(() => {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    let timer: ReturnType<typeof setTimeout>;
    if (phase === "asking") timer = setTimeout(() => setPhase("thinking"), 900);
    else if (phase === "thinking") timer = setTimeout(() => setPhase("answering"), 1100);
    else if (typed < current.answer.length) timer = setTimeout(() => setTyped((t) => (reduce ? current.answer.length : t + 2)), 22);
    else
      timer = setTimeout(() => {
        setIndex((i) => (i + 1) % exchanges.length);
        setTyped(0);
        setPhase("asking");
      }, 3600);
    return () => clearTimeout(timer);
  }, [phase, typed, current.answer.length]);

  return (
    <div className="relative w-full max-w-md">
      <div
        className="absolute -inset-10 -z-10 rounded-full opacity-50 blur-3xl transition-colors duration-1000"
        style={{ background: `radial-gradient(circle, ${current.accent}55, transparent 65%)` }}
      />
      <div className="glass overflow-hidden rounded-3xl shadow-2xl shadow-black/60">
        <div className="flex items-center gap-3 border-b border-line px-5 py-4">
          <div className="relative size-12 overflow-hidden rounded-2xl ring-1 ring-white/10">
            <AnimatePresence mode="popLayout">
              <motion.div key={guide.id} initial={{ opacity: 0, scale: 1.15 }} animate={{ opacity: 1, scale: 1 }} exit={{ opacity: 0 }} transition={{ duration: 0.6 }} className="absolute inset-0">
                <Image src={guide.portrait} alt={guide.name} fill sizes="48px" className="object-cover object-[50%_30%]" />
              </motion.div>
            </AnimatePresence>
          </div>
          <div className="min-w-0 flex-1">
            <p className="truncate font-semibold">{guide.name}</p>
            <p className="truncate text-xs text-mute">{guide.role} · {current.world}</p>
          </div>
          <span className="inline-flex items-center gap-2 rounded-full bg-white/5 px-2.5 py-1 text-[11px] text-paper/70">
            <LiveDot color={current.accent} /> On-device
          </span>
        </div>
        <div className="flex min-h-[230px] flex-col gap-3 px-5 py-5">
          <AnimatePresence mode="wait">
            <motion.div key={index} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }} transition={{ duration: 0.35 }} className="flex flex-col gap-3">
              <div className="ml-auto max-w-[85%] rounded-2xl rounded-br-md bg-paper px-4 py-2.5 text-sm text-ink">{current.question}</div>
              {phase === "thinking" && (
                <div className="typing flex w-16 gap-1 rounded-2xl rounded-bl-md bg-white/8 px-4 py-3.5" aria-label="Thinking">
                  <span className="size-1.5 rounded-full bg-paper/80" />
                  <span className="size-1.5 rounded-full bg-paper/80" />
                  <span className="size-1.5 rounded-full bg-paper/80" />
                </div>
              )}
              {phase === "answering" && (
                <div className="max-w-[92%] rounded-2xl rounded-bl-md bg-white/[0.07] px-4 py-3 text-sm leading-relaxed text-paper/90">
                  {current.answer.slice(0, typed)}
                  {typed < current.answer.length && <span className="ml-0.5 inline-block h-4 w-[2px] translate-y-0.5 animate-pulse bg-paper/70" />}
                </div>
              )}
            </motion.div>
          </AnimatePresence>
        </div>
        <div className="flex items-center gap-1.5 border-t border-line px-5 py-3">
          {exchanges.map((e, i) => (
            <span key={e.guide} className="h-1 flex-1 rounded-full transition-all duration-500" style={{ background: i === index ? e.accent : "rgba(255,255,255,0.12)" }} />
          ))}
        </div>
      </div>
    </div>
  );
}
