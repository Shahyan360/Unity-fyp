"use client";

import { useSyncExternalStore } from "react";

/** Visitor preferences, remembered in this browser only. */
export interface Prefs {
  /** Size of conversation text and captions. */
  textSize: "md" | "lg" | "xl";
  /** Camera drift, flights and interface animation. */
  motion: "system" | "reduce" | "full";
  /** Solid panels and stronger outlines. */
  contrast: boolean;
  /** Guides speak their replies aloud. */
  voice: boolean;
  /** Neural voices are an ~88 MB download: automatic on fast desktop connections, or on/off. */
  studioVoices: "auto" | "on" | "off";
}

const KEY = "lumen.prefs";
export const DEFAULT_PREFS: Prefs = { textSize: "md", motion: "system", contrast: false, voice: true, studioVoices: "auto" };

let cache: Prefs | null = null;
const listeners = new Set<() => void>();

export function readPrefs(): Prefs {
  if (cache) return cache;
  if (typeof window === "undefined") return DEFAULT_PREFS;
  try {
    const raw = JSON.parse(localStorage.getItem(KEY) ?? "{}");
    // Earlier versions stored the voice switch on its own.
    const legacyVoice = localStorage.getItem("lumen.voice");
    cache = { ...DEFAULT_PREFS, ...(raw && typeof raw === "object" ? raw : {}) };
    if (legacyVoice === "off" && raw.voice === undefined) cache = { ...cache!, voice: false };
  } catch {
    cache = DEFAULT_PREFS;
  }
  return cache!;
}

export function setPrefs(patch: Partial<Prefs>) {
  cache = { ...readPrefs(), ...patch };
  try {
    localStorage.setItem(KEY, JSON.stringify(cache));
    localStorage.setItem("lumen.voice", cache.voice ? "on" : "off");
  } catch {
    /* private mode: keep for this visit */
  }
  applyPrefs(cache);
  listeners.forEach((l) => l());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  const media = window.matchMedia("(prefers-reduced-motion: reduce)");
  const onMedia = () => {
    applyPrefs();
    listener();
  };
  media.addEventListener("change", onMedia);
  return () => {
    listeners.delete(listener);
    media.removeEventListener("change", onMedia);
  };
}

export function usePrefs(): Prefs {
  return useSyncExternalStore(subscribe, readPrefs, () => DEFAULT_PREFS);
}

export function reducedMotion(p: Prefs = readPrefs()) {
  if (p.motion === "reduce") return true;
  if (p.motion === "full") return false;
  return typeof window !== "undefined" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

/** Mirrors preferences onto <html> so CSS can respond. */
export function applyPrefs(p: Prefs = readPrefs()) {
  if (typeof document === "undefined") return;
  const el = document.documentElement;
  el.dataset.motion = reducedMotion(p) ? "reduce" : "full";
  el.dataset.text = p.textSize;
  el.dataset.contrast = p.contrast ? "high" : "normal";
}
