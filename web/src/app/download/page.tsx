import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { ArrowRight, Code2, Cpu, HardDrive, Mic, MonitorDown, ShieldCheck, Volume2 } from "lucide-react";
import { SiteNav } from "@/components/landing/SiteNav";
import { Footer } from "@/components/landing/Footer";
import { DOWNLOAD_URL, REPO_URL } from "@/lib/content";

export const metadata: Metadata = {
  title: "Desktop app",
  description: "Run Lumen's full 3D worlds with a local language model, studio-quality voices and speech recognition on your own Windows PC.",
};

const steps = [
  { title: "Get the project", body: <>Download the latest Windows release, or clone the <a className="underline" href={REPO_URL}>source repository</a>.</> },
  { title: "Install the local AI", body: <>Install <a className="underline" href="https://ollama.com/download" target="_blank" rel="noreferrer">Ollama</a>. The first launch downloads the open Qwen 3.5 (2B) model, about 1.9 GB, and prepares a lean text-only copy.</> },
  { title: "Start Lumen", body: <>Run <code className="rounded bg-white/10 px-1.5 py-0.5 text-[13px]">Start-Lumen-Hybrid.cmd</code>. It starts the local runtime, warms the voices and opens the 3D world.</> },
  { title: "Connect the web app (optional)", body: <>While the runtime is running, this website detects it automatically and uses its model, voices and microphone transcription.</> },
];

const features = [
  { icon: Cpu, title: "Local language model", body: "Qwen 3.5 runs through Ollama on your GPU or CPU. No API keys, no cloud." },
  { icon: Volume2, title: "Studio-quality voices", body: "Each guide has a distinct Kokoro neural voice, streamed sentence by sentence." },
  { icon: Mic, title: "Speech recognition", body: "Whisper transcribes your microphone locally, so you can simply talk." },
  { icon: ShieldCheck, title: "Private by design", body: "Conversations, audio and accounts stay on your computer." },
];

export default function DownloadPage() {
  return (
    <>
      <SiteNav />
      <main className="relative isolate overflow-hidden pt-36 pb-24">
        <div className="absolute inset-x-0 top-0 -z-10 h-[640px]">
          <Image src="/media/scene-arena.webp" alt="" fill priority sizes="100vw" className="object-cover opacity-30" />
          <div className="absolute inset-0 bg-gradient-to-b from-ink/50 via-ink/80 to-ink" />
        </div>
        <section className="mx-auto max-w-5xl px-6 text-center">
          <p className="text-xs font-semibold uppercase tracking-[0.25em] text-glow">Lumen for Windows</p>
          <h1 className="display text-balance mt-5 text-5xl font-light leading-tight sm:text-6xl">The full 3D world, <span className="italic text-glow">running on your PC</span></h1>
          <p className="text-pretty mx-auto mt-6 max-w-2xl text-lg text-paper/65">
            Walk the Forum, browse the museum and talk to every guide with a local model, natural voices and hands-free speech — all without an internet connection.
          </p>
          <div className="mt-10 flex flex-wrap justify-center gap-3">
            <a href={DOWNLOAD_URL} className="group inline-flex items-center gap-2 rounded-full bg-paper px-7 py-4 font-semibold text-ink shadow-[0_0_50px_-8px_rgba(242,194,107,0.7)] transition hover:bg-white">
              <MonitorDown className="size-5" /> Windows releases <ArrowRight className="size-4 transition group-hover:translate-x-1" />
            </a>
            <a href={REPO_URL} className="glass inline-flex items-center gap-2 rounded-full px-6 py-4 font-medium transition hover:bg-white/10">
              <Code2 className="size-5" /> Source code
            </a>
          </div>
          <p className="mt-5 text-sm text-mute">Windows 10 or 11 · 8 GB RAM minimum, 16 GB recommended · about 6 GB of disk space · a GPU is optional</p>
        </section>

        <section className="mx-auto mt-20 grid max-w-6xl gap-4 px-6 sm:grid-cols-2 lg:grid-cols-4">
          {features.map(({ icon: Icon, title, body }) => (
            <div key={title} className="glass rounded-2xl p-6">
              <Icon className="size-5 text-glow" />
              <h2 className="mt-4 font-semibold">{title}</h2>
              <p className="mt-2 text-sm leading-relaxed text-paper/60">{body}</p>
            </div>
          ))}
        </section>

        <section className="mx-auto mt-20 max-w-3xl px-6">
          <h2 className="display text-3xl font-light">Set up in four steps</h2>
          <ol className="mt-8 space-y-4">
            {steps.map((step, i) => (
              <li key={step.title} className="glass flex gap-5 rounded-2xl p-6">
                <span className="display grid size-10 shrink-0 place-items-center rounded-full bg-glow/15 text-lg text-glow">{i + 1}</span>
                <div>
                  <h3 className="font-semibold">{step.title}</h3>
                  <p className="mt-1.5 text-sm leading-relaxed text-paper/65">{step.body}</p>
                </div>
              </li>
            ))}
          </ol>
          <div className="mt-10 flex items-start gap-4 rounded-2xl border border-line p-6 text-sm text-paper/65">
            <HardDrive className="mt-0.5 size-5 shrink-0 text-paper/50" />
            <p>
              No Windows PC? You can still explore in the browser: <Link href="/signup" className="text-paper underline">create a free account</Link> and enable on-device AI in a
              recent Chrome or Edge with WebGPU.
            </p>
          </div>
        </section>
      </main>
      <Footer />
    </>
  );
}
