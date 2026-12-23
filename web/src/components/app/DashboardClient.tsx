"use client";

import Link from "next/link";
import { motion } from "motion/react";
import { Cpu, Laptop, Loader2, Wifi } from "lucide-react";
import { useEffect, useState, useSyncExternalStore } from "react";
import { hasCachedBrowserModel, probeDesktop, webGpuSupport } from "@/lib/engine/engine";
import { LiveDot } from "@/components/Brand";

const noSubscribe = () => () => {};
function dayPart() {
  const h = new Date().getHours();
  return h < 5 ? "Up late" : h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening";
}

export function Greeting({ name }: { name: string }) {
  const part = useSyncExternalStore(noSubscribe, dayPart, () => "Welcome back");
  return (
    <motion.h1 initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.8, ease: [0.22, 1, 0.36, 1] }} className="display text-5xl font-light sm:text-6xl">
      {part}, <span className="shimmer italic">{name}</span>
    </motion.h1>
  );
}

type Status = { state: "checking" } | { state: "desktop"; model?: string; voice?: string } | { state: "browser"; cached: boolean } | { state: "offline"; reason?: string };

export function RuntimeCard() {
  const [status, setStatus] = useState<Status>({ state: "checking" });
  useEffect(() => {
    let live = true;
    (async () => {
      const desktop = await probeDesktop();
      if (!live) return;
      if (desktop.ok) return setStatus({ state: "desktop", model: desktop.model, voice: desktop.voice });
      const gpu = await webGpuSupport();
      if (!live) return;
      if (gpu.supported) return setStatus({ state: "browser", cached: await hasCachedBrowserModel() });
      setStatus({ state: "offline", reason: gpu.reason });
    })();
    return () => { live = false; };
  }, []);

  const body = (() => {
    switch (status.state) {
      case "checking":
        return { icon: <Loader2 className="size-5 animate-spin" />, title: "Checking this device…", text: "Looking for the Lumen runtime and graphics support.", dot: "#9aa3ad" };
      case "desktop":
        return { icon: <Laptop className="size-5" />, title: "Desktop runtime connected", text: `${status.model ?? "Local model"} with ${status.voice === "kokoro" ? "studio-quality" : "neural"} voices. Fastest answers, fully private.`, dot: "#6fd3a0" };
      case "browser":
        return { icon: <Cpu className="size-5" />, title: status.cached ? "On-device AI ready" : "On-device AI available", text: status.cached ? "The model is saved in this browser and runs on your graphics card, even offline." : "Your browser supports WebGPU. Enable it inside any world for full conversations.", dot: status.cached ? "#6fd3a0" : "#f2c26b" };
      default:
        return { icon: <Wifi className="size-5" />, title: "Knowledge mode", text: `${status.reason ?? "Generation isn't available here."} Guides answer from verified notes; install the desktop app for full conversations.`, dot: "#f2a65a" };
    }
  })();

  return (
    <div className="glass flex flex-col rounded-3xl p-7">
      <div className="flex items-center justify-between">
        <span className="grid size-11 place-items-center rounded-2xl bg-white/5 text-glow">{body.icon}</span>
        <span className="inline-flex items-center gap-2 text-xs text-paper/60"><LiveDot color={body.dot} /> This device</span>
      </div>
      <h2 className="mt-5 text-lg font-semibold">{body.title}</h2>
      <p className="mt-2 text-sm leading-relaxed text-paper/60">{body.text}</p>
      <div className="mt-auto flex gap-4 pt-6 text-sm">
        <Link href="/download" className="text-paper/80 underline-offset-4 hover:underline">Desktop app</Link>
        <Link href="/app/settings" className="text-paper/80 underline-offset-4 hover:underline">AI settings</Link>
      </div>
    </div>
  );
}
