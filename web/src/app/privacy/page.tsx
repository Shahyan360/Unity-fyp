import type { Metadata } from "next";
import { SiteNav } from "@/components/landing/SiteNav";
import { Footer } from "@/components/landing/Footer";

export const metadata: Metadata = { title: "Privacy", description: "What Lumen stores, what it never collects, and how to delete your data." };

const sections = [
  {
    title: "How your questions are answered",
    body: "By default, Live AI sends the question you type or say, plus the last few turns of that conversation, to an open-weight language model hosted through Vercel's AI Gateway, and streams the reply back. Lumen does not store your conversations on its servers, and microphone audio is transcribed by your browser, not by Lumen. For full privacy, choose on-device AI or the desktop runtime in any world: then nothing you ask leaves your computer.",
  },
  {
    title: "What your account stores",
    body: "Your name, email address, a salted bcrypt hash of your password (never the password itself), and simple progress events: which worlds you visited, how many conversations you had in each, and the names of exhibits you explored. This lets your progress follow you between devices.",
  },
  {
    title: "Cookies",
    body: "One essential, HTTP-only cookie keeps you signed in for up to 30 days. There are no advertising or analytics cookies. Your AI engine and voice choices are saved in your browser's local storage.",
  },
  {
    title: "Browser models and downloads",
    body: "If you enable on-device AI, the browser downloads open model weights once from a public model host and caches them locally. After that the model works offline. You can clear it at any time from your browser's site data settings.",
  },
  {
    title: "Your control",
    body: "You can change your name or password, sign out of every device, or permanently delete your account and all progress from Settings. Deletion is immediate.",
  },
  {
    title: "Characters and content",
    body: "Guides are fictional AI characters and can make mistakes. Historical scenes are interpretive reconstructions and museum objects are digital replicas. Lumen is a Final Year Project (FYP-F25-35) and is provided for learning.",
  },
];

export default function PrivacyPage() {
  return (
    <>
      <SiteNav />
      <main className="mx-auto max-w-3xl px-6 pt-36 pb-24">
        <p className="text-xs font-semibold uppercase tracking-[0.25em] text-glow">Privacy</p>
        <h1 className="display mt-4 text-5xl font-light">Privacy</h1>
        <p className="mt-5 text-lg text-paper/65">What Lumen stores, what it never collects, and how to keep everything on your own device.</p>
        <div className="mt-12 space-y-10">
          {sections.map((s) => (
            <section key={s.title}>
              <h2 className="text-xl font-semibold">{s.title}</h2>
              <p className="mt-3 leading-relaxed text-paper/70">{s.body}</p>
            </section>
          ))}
        </div>
        <p className="mt-14 text-sm text-mute">Last updated 23 December 2026.</p>
      </main>
      <Footer />
    </>
  );
}
