"use client";

import { GUIDES, type GuideId } from "@/lib/content";
import { runtimeUrl } from "./engine";
import { kokoroSpeak, kokoroState } from "./kokoro";

export type VoiceMode = "desktop" | "kokoro" | "browser";

/** Splits text into sentences so speech can start after the first one. */
export const sentences = (text: string) => text.match(/[^.!?]+[.!?]+\S*\s*|[^.!?]+$/g)?.map((s) => s.trim()).filter(Boolean) ?? [text];

/* ------------------------------------------------------------- speaking -- */

type Item = { text: string; guide: GuideId };

/**
 * Speaks sentences in order with the guide's neural voice (Kokoro in the
 * browser, or the desktop runtime), synthesising the next sentence while the
 * current one plays. Falls back to the browser's own speech voices.
 */
export class Speaker {
  private queue: Item[] = [];
  private playing = false;
  private prefetch: { item: Item; audio: Promise<Blob | null> } | null = null;
  private audio: HTMLAudioElement | null = null;
  private context: AudioContext | null = null;
  private analyser: AnalyserNode | null = null;
  private generation = 0;
  level = 0;
  speaking = false;
  constructor(public mode: () => VoiceMode, private onState: (speaking: boolean) => void) {}

  private neural() {
    const m = this.mode();
    return m === "desktop" || (m === "kokoro" && kokoroState() === "ready");
  }

  say(text: string, guide: GuideId) {
    if (!text.trim()) return;
    this.queue.push({ text, guide });
    if (!this.playing) void this.run(this.generation);
  }

  stop() {
    this.generation++;
    this.queue = [];
    this.prefetch = null;
    this.audio?.pause();
    if (typeof speechSynthesis !== "undefined") speechSynthesis.cancel();
    this.setSpeaking(false);
    this.playing = false;
  }

  private setSpeaking(value: boolean) {
    if (this.speaking !== value) {
      this.speaking = value;
      this.onState(value);
    }
  }

  private fetchVoice(item: Item): Promise<Blob | null> {
    if (this.mode() === "kokoro") {
      const profile = GUIDES[item.guide].voice;
      return kokoroSpeak(item.text, profile.kokoro, profile.rate).catch(() => null);
    }
    return fetch(runtimeUrl() + "/speech/synthesize", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ text: item.text, speaker_id: item.guide }),
    })
      .then((r) => (r.ok ? r.blob() : null))
      .catch(() => null);
  }

  private async run(generation: number) {
    this.playing = true;
    while (this.queue.length && generation === this.generation) {
      const item = this.queue.shift()!;
      let blob: Promise<Blob | null> | null = null;
      if (this.neural()) {
        blob = this.prefetch && this.prefetch.item === item ? this.prefetch.audio : this.fetchVoice(item);
        this.prefetch = null;
      }
      // Start the next sentence's synthesis now.
      if (this.neural() && this.queue[0]) this.prefetch = { item: this.queue[0], audio: this.fetchVoice(this.queue[0]) };
      const audio = blob ? await blob : null;
      if (generation !== this.generation) return;
      if (audio) await this.playBlob(audio, generation);
      else await this.speakBrowser(item, generation);
    }
    if (generation === this.generation) {
      this.playing = false;
      this.setSpeaking(false);
    }
  }

  private ensureAnalyser() {
    if (this.context) return;
    this.context = new AudioContext();
    this.analyser = this.context.createAnalyser();
    this.analyser.fftSize = 256;
    this.analyser.connect(this.context.destination);
    this.audio = new Audio();
    this.context.createMediaElementSource(this.audio).connect(this.analyser);
    const data = new Uint8Array(this.analyser.frequencyBinCount);
    const tick = () => {
      if (this.analyser && this.speaking) {
        this.analyser.getByteTimeDomainData(data);
        let sum = 0;
        for (const v of data) sum += ((v - 128) / 128) ** 2;
        this.level = Math.min(1, Math.sqrt(sum / data.length) * 4);
      } else this.level *= 0.85;
      requestAnimationFrame(tick);
    };
    tick();
  }

  private playBlob(blob: Blob, generation: number) {
    this.ensureAnalyser();
    void this.context!.resume();
    const url = URL.createObjectURL(blob);
    return new Promise<void>((resolve) => {
      const audio = this.audio!;
      const done = () => {
        URL.revokeObjectURL(url);
        resolve();
      };
      audio.onended = done;
      audio.onerror = done;
      audio.src = url;
      this.setSpeaking(true);
      audio.play().catch(done);
      const check = setInterval(() => {
        if (generation !== this.generation) {
          clearInterval(check);
          audio.pause();
          done();
        } else if (audio.ended) clearInterval(check);
      }, 120);
    });
  }

  private speakBrowser(item: Item, generation: number) {
    if (typeof speechSynthesis === "undefined") return Promise.resolve();
    return new Promise<void>((resolve) => {
      const utterance = new SpeechSynthesisUtterance(item.text);
      const voice = pickBrowserVoice(item.guide);
      const profile = GUIDES[item.guide].voice;
      if (voice) utterance.voice = voice;
      utterance.lang = voice?.lang ?? profile.lang;
      utterance.pitch = profile.pitch;
      utterance.rate = profile.rate;
      let pulse: ReturnType<typeof setInterval> | null = null;
      const finish = () => {
        if (pulse) clearInterval(pulse);
        this.level = 0;
        resolve();
      };
      utterance.onstart = () => {
        this.setSpeaking(true);
        // Browser speech exposes no audio level; animate a gentle natural pulse.
        pulse = setInterval(() => (this.level = 0.25 + Math.random() * 0.5), 110);
      };
      utterance.onend = finish;
      utterance.onerror = finish;
      if (generation !== this.generation) return finish();
      speechSynthesis.speak(utterance);
    });
  }
}

const FEMALE = /female|zira|aria|jenny|sonia|libby|hazel|susan|samantha|karen|moira|tessa|fiona|victoria|serena|natasha|emma|ava|allison/i;
const MALE = /male|david|guy|ryan|george|mark|james|daniel|alex|fred|oliver|thomas|arthur|christopher|eric|brian|andrew|william/i;

export function pickBrowserVoice(guide: GuideId): SpeechSynthesisVoice | null {
  if (typeof speechSynthesis === "undefined") return null;
  const voices = speechSynthesis.getVoices().filter((v) => v.lang.startsWith("en"));
  if (!voices.length) return null;
  const profile = GUIDES[guide].voice;
  const genderOk = (v: SpeechSynthesisVoice) => (profile.gender === "female" ? FEMALE.test(v.name) && !/\bmale\b/i.test(v.name) : MALE.test(v.name) && !FEMALE.test(v.name));
  const natural = (v: SpeechSynthesisVoice) => /natural|neural|online|premium|enhanced/i.test(v.name);
  const ranked = [...voices].sort((a, b) => {
    const score = (v: SpeechSynthesisVoice) => (genderOk(v) ? 4 : 0) + (v.lang === profile.lang ? 2 : 0) + (natural(v) ? 3 : 0);
    return score(b) - score(a);
  });
  // Give guides of the same profile different voices where possible.
  const order: GuideId[] = ["kai", "aurelius", "lucius", "orion", "theo", "maya"];
  const candidates = ranked.filter(genderOk);
  if (candidates.length > 1) return candidates[order.indexOf(guide) % Math.min(candidates.length, 3)];
  return ranked[0];
}

/* ------------------------------------------------------------ listening -- */

type Recognition = {
  lang: string; interimResults: boolean; continuous: boolean;
  onresult: ((e: { results: ArrayLike<ArrayLike<{ transcript: string }> & { isFinal: boolean }> }) => void) | null;
  onerror: ((e: { error: string }) => void) | null; onend: (() => void) | null; start(): void; stop(): void;
};

export function browserRecognitionAvailable() {
  const w = window as unknown as { SpeechRecognition?: unknown; webkitSpeechRecognition?: unknown };
  return Boolean(w.SpeechRecognition || w.webkitSpeechRecognition);
}

/** Records the microphone as 16 kHz mono WAV for the desktop runtime's Whisper model. */
export class WavRecorder {
  private context: AudioContext | null = null;
  private stream: MediaStream | null = null;
  private node: ScriptProcessorNode | null = null;
  private chunks: Float32Array[] = [];
  private rate = 48000;
  level = 0;

  async start() {
    this.stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, channelCount: 1 } });
    this.context = new AudioContext();
    this.rate = this.context.sampleRate;
    const source = this.context.createMediaStreamSource(this.stream);
    this.node = this.context.createScriptProcessor(4096, 1, 1);
    this.chunks = [];
    this.node.onaudioprocess = (e) => {
      const data = e.inputBuffer.getChannelData(0);
      this.chunks.push(new Float32Array(data));
      let sum = 0;
      for (let i = 0; i < data.length; i += 16) sum += data[i] * data[i];
      this.level = Math.min(1, Math.sqrt(sum / (data.length / 16)) * 6);
    };
    source.connect(this.node);
    this.node.connect(this.context.destination);
  }

  async stop(): Promise<Blob> {
    this.node?.disconnect();
    this.stream?.getTracks().forEach((t) => t.stop());
    await this.context?.close();
    const length = this.chunks.reduce((n, c) => n + c.length, 0);
    const merged = new Float32Array(length);
    let offset = 0;
    for (const c of this.chunks) {
      merged.set(c, offset);
      offset += c.length;
    }
    // Downsample to 16 kHz with simple averaging.
    const ratio = this.rate / 16000;
    const out = new Int16Array(Math.floor(merged.length / ratio));
    for (let i = 0; i < out.length; i++) {
      const start = Math.floor(i * ratio), end = Math.min(merged.length, Math.floor((i + 1) * ratio));
      let sum = 0;
      for (let j = start; j < end; j++) sum += merged[j];
      const v = Math.max(-1, Math.min(1, sum / Math.max(1, end - start)));
      out[i] = v * 32767;
    }
    const header = new ArrayBuffer(44);
    const view = new DataView(header);
    const write = (o: number, s: string) => [...s].forEach((ch, i) => view.setUint8(o + i, ch.charCodeAt(0)));
    write(0, "RIFF"); view.setUint32(4, 36 + out.byteLength, true); write(8, "WAVE"); write(12, "fmt ");
    view.setUint32(16, 16, true); view.setUint16(20, 1, true); view.setUint16(22, 1, true); view.setUint32(24, 16000, true);
    view.setUint32(28, 32000, true); view.setUint16(32, 2, true); view.setUint16(34, 16, true); write(36, "data"); view.setUint32(40, out.byteLength, true);
    return new Blob([header, out.buffer], { type: "audio/wav" });
  }
}

export async function transcribeWithRuntime(wav: Blob): Promise<string> {
  const response = await fetch(runtimeUrl() + "/transcribe", { method: "POST", headers: { "Content-Type": "audio/wav" }, body: wav });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(data.error || "Speech recognition failed.");
  return (data.text ?? data.transcript ?? "").trim();
}

export function listenInBrowser(onText: (text: string, final: boolean) => void, onEnd: (error?: string) => void): () => void {
  const w = window as unknown as { SpeechRecognition?: new () => Recognition; webkitSpeechRecognition?: new () => Recognition };
  const Impl = w.SpeechRecognition || w.webkitSpeechRecognition;
  if (!Impl) {
    onEnd("Voice input isn't available in this browser.");
    return () => {};
  }
  const recognition = new Impl();
  recognition.lang = "en-US";
  recognition.interimResults = true;
  recognition.continuous = false;
  recognition.onresult = (event) => {
    let text = "";
    let final = false;
    for (let i = 0; i < event.results.length; i++) {
      text += event.results[i][0].transcript;
      final ||= event.results[i].isFinal;
    }
    onText(text, final);
  };
  recognition.onerror = (e) => onEnd(e.error === "not-allowed" ? "Microphone permission was denied." : e.error === "no-speech" ? "I didn't hear anything — try again." : undefined);
  recognition.onend = () => onEnd();
  recognition.start();
  return () => recognition.stop();
}
