"use client";

import { ChevronRight, Keyboard, Sparkles } from "lucide-react";
import { setPrefs, usePrefs } from "@/lib/prefs";
import { STUDIO_VOICES_MB, type VoiceState } from "@/lib/engine/kokoro";
import { Segmented, Sheet, Toggle } from "./Sheet";

export function SettingsSheet({ engineTitle, engineDetail, voices, onEngine, onLoadVoices, onHelp, onClose }: {
  engineTitle: string;
  engineDetail: string;
  voices: { state: VoiceState; progress: number };
  onEngine: () => void;
  onLoadVoices: () => void;
  onHelp: () => void;
  onClose: () => void;
}) {
  const prefs = usePrefs();
  const voiceStatus =
    voices.state === "ready" ? "Studio voices are on." : voices.state === "loading" ? `Downloading studio voices · ${Math.round(voices.progress * 100)}%` : voices.state === "slow" ? "This device is too busy for studio voices, so guides use the browser's voices." : voices.state === "error" ? "Studio voices couldn't load, so guides use the browser's voices." : "Guides use your browser's built-in voices.";
  return (
    <Sheet title="Settings" kicker="Your experience" onClose={onClose}>
      <section aria-labelledby="s-ai">
        <h3 id="s-ai" className="text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">Answers</h3>
        <button onClick={onEngine} className="mt-2 flex w-full items-center gap-3 rounded-2xl border border-line bg-white/[0.03] px-4 py-3 text-left transition hover:bg-white/[0.06]">
          <span className="grid size-9 place-items-center rounded-full bg-white/10 text-glow"><Sparkles className="size-4" /></span>
          <span className="min-w-0 flex-1">
            <span className="block text-sm font-medium">{engineTitle}</span>
            <span className="block truncate text-xs text-paper/55">{engineDetail}</span>
          </span>
          <ChevronRight className="size-4 text-paper/40" />
        </button>
      </section>

      <section aria-labelledby="s-voice" className="mt-7">
        <h3 id="s-voice" className="text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">Voice</h3>
        <div className="mt-2 space-y-1">
          <Toggle label="Guides speak aloud" detail="Every reply is also shown as text." checked={prefs.voice} onChange={(voice) => setPrefs({ voice })} />
          <div className="rounded-2xl px-1 py-2">
            <p className="text-sm font-medium">Studio voices</p>
            <p className="mt-0.5 text-xs leading-relaxed text-paper/55">Natural neural voices, about {STUDIO_VOICES_MB} MB, downloaded once and kept by your browser. {voiceStatus}</p>
            <Segmented
              label="Studio voices"
              value={prefs.studioVoices}
              options={[{ value: "auto", label: "Automatic" }, { value: "on", label: "On" }, { value: "off", label: "Off" }]}
              onChange={(studioVoices) => {
                setPrefs({ studioVoices });
                if (studioVoices === "on") onLoadVoices();
              }}
            />
            <p className="mt-1.5 text-[11px] text-paper/40">Automatic downloads them only on fast, unmetered desktop connections.</p>
          </div>
        </div>
      </section>

      <section aria-labelledby="s-read" className="mt-7">
        <h3 id="s-read" className="text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">Reading and comfort</h3>
        <p className="mt-3 text-sm font-medium">Text size</p>
        <Segmented label="Text size" value={prefs.textSize} options={[{ value: "md", label: "Standard" }, { value: "lg", label: "Large" }, { value: "xl", label: "Largest" }]} onChange={(textSize) => setPrefs({ textSize })} />
        <p className="mt-5 text-sm font-medium">Motion</p>
        <p className="mt-0.5 text-xs text-paper/55">Camera drift, flights between views and interface animation.</p>
        <Segmented label="Motion" value={prefs.motion} options={[{ value: "system", label: "Match device" }, { value: "reduce", label: "Reduced" }, { value: "full", label: "Full" }]} onChange={(motion) => setPrefs({ motion })} />
        <div className="mt-4">
          <Toggle label="High-contrast panels" detail="Solid backgrounds and stronger outlines behind text." checked={prefs.contrast} onChange={(contrast) => setPrefs({ contrast })} />
        </div>
      </section>

      <button onClick={onHelp} className="mt-7 flex w-full items-center gap-3 rounded-2xl border border-line px-4 py-3 text-left text-sm transition hover:bg-white/[0.05]">
        <Keyboard className="size-4 text-paper/60" /> Controls and keyboard shortcuts <ChevronRight className="ml-auto size-4 text-paper/40" />
      </button>
      <p className="mt-6 text-xs leading-relaxed text-paper/45">Settings are saved in this browser only.</p>
    </Sheet>
  );
}

const KEYS: [string, string][] = [
  ["T", "Switch between talking and walking"],
  ["/", "Type a message"],
  ["M", "Speak (press again to stop)"],
  ["Esc", "Stop the guide speaking, or close a panel"],
  ["J", "Open your journal"],
  ["?", "Show these controls"],
];
const WALK: [string, string][] = [
  ["W S or ↑ ↓", "Walk forward and back"],
  ["A D", "Step sideways"],
  ["← →", "Turn"],
  ["Shift", "Walk faster"],
  ["Drag", "Look around"],
  ["Tap or click the ground", "Walk there"],
  ["E", "Ask about what you're looking at"],
];

export function HelpSheet({ guideName, onClose }: { guideName: string; onClose: () => void }) {
  return (
    <Sheet title="How to explore" kicker="Controls" onClose={onClose}>
      <ol className="space-y-3 text-sm leading-relaxed text-paper/80">
        <li><b className="text-paper">Talk.</b> Type or tap the microphone and ask {guideName} anything. Replies appear as text and are spoken aloud.</li>
        <li><b className="text-paper">Look closer.</b> Open the journal or tap a glowing marker to hear about a landmark or exhibit.</li>
        <li><b className="text-paper">Walk around.</b> Switch to walking to explore the world yourself; your guide stays nearby.</li>
        <li><b className="text-paper">Travel.</b> Ask &ldquo;take me to the museum&rdquo;, or go back to the portals.</li>
      </ol>
      <h3 className="mt-7 text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">Keyboard</h3>
      <dl className="mt-2 divide-y divide-line">
        {KEYS.map(([k, v]) => (
          <div key={k} className="flex items-center justify-between gap-4 py-2.5 text-sm">
            <dt><kbd className="rounded-md border border-white/20 bg-white/[0.06] px-2 py-0.5 font-mono text-xs">{k}</kbd></dt>
            <dd className="text-right text-paper/70">{v}</dd>
          </div>
        ))}
      </dl>
      <h3 className="mt-7 text-xs font-semibold uppercase tracking-[0.18em] text-paper/50">While walking</h3>
      <dl className="mt-2 divide-y divide-line">
        {WALK.map(([k, v]) => (
          <div key={k} className="flex items-center justify-between gap-4 py-2.5 text-sm">
            <dt><kbd className="rounded-md border border-white/20 bg-white/[0.06] px-2 py-0.5 font-mono text-xs">{k}</kbd></dt>
            <dd className="text-right text-paper/70">{v}</dd>
          </div>
        ))}
      </dl>
      <p className="mt-6 text-xs leading-relaxed text-paper/45">Voice input works in Chrome, Edge and Safari. Everything can also be done by typing and tapping.</p>
    </Sheet>
  );
}
