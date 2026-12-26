"use client";

import type { GuideId, WorldId } from "@/lib/content";

/** One thing a visitor discovered, with the guide's own one-line takeaway. */
export interface JournalEntry {
  name: string;
  takeaway: string;
  guide: GuideId;
  at: number;
}

const key = (world: WorldId) => `lumen.journal.${world}`;

export function readJournal(world: WorldId): Record<string, JournalEntry> {
  try {
    const data = JSON.parse(localStorage.getItem(key(world)) ?? "{}");
    return data && typeof data === "object" ? data : {};
  } catch {
    return {};
  }
}

export function saveTakeaway(world: WorldId, entry: JournalEntry) {
  const all = { ...readJournal(world), [entry.name]: entry };
  try {
    localStorage.setItem(key(world), JSON.stringify(all));
  } catch {
    /* storage full or blocked: the journal simply won't persist */
  }
  return all;
}

/** The first one or two sentences of a reply, kept short enough for a postcard. */
export function takeawayFrom(text: string) {
  const parts = text.replace(/\s+/g, " ").trim().match(/[^.!?]+[.!?]+/g) ?? [text.trim()];
  let out = parts[0]?.trim() ?? "";
  if (out.length < 90 && parts[1]) out = `${out} ${parts[1].trim()}`;
  return out.length > 230 ? `${out.slice(0, 227).replace(/\s+\S*$/, "")}…` : out;
}

/** The last world a visitor was in, so the portal can offer to continue. */
export function rememberVisit(slug: string) {
  try {
    localStorage.setItem("lumen.lastWorld", JSON.stringify({ slug, at: Date.now() }));
  } catch {
    /* ignore */
  }
}

export function lastVisit(): { slug: string; at: number } | null {
  try {
    const v = JSON.parse(localStorage.getItem("lumen.lastWorld") ?? "null");
    return v && typeof v.slug === "string" ? v : null;
  } catch {
    return null;
  }
}

export function foundCount(world: WorldId) {
  try {
    const local = JSON.parse(localStorage.getItem(`lumen.found.${world}`) ?? "[]");
    return Array.isArray(local) ? local.length : 0;
  } catch {
    return 0;
  }
}
