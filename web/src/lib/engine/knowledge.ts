// Same retrieval as embodied-ai-backend/app.py read_knowledge(): stemmed terms,
// a few synonyms, and less weight for words that appear on most lines.
import data from "@/data/knowledge.json";
import { CONVERSATION_RULES, GUIDES, worldById, type GuideId, type WorldId } from "@/lib/content";

const KNOWLEDGE = data as Record<string, string[]>;

const STOP = new Set(("a an and are as at be been being between by did do does for from had has have he her hers him his i if in into is it its me my of on or our ours she so than that the their them they this those to us was we were what when where which who why will you your about after also could explain give hello help here how just like make many please show some tell there with would " +
  "one two idea ideas note notes thing things something anything interesting fact facts know want learn more really very much can use used often usually such other most all not but only out now new good time").split(" "));

const SYNONYMS: Record<string, string[]> = {
  eat: ["food", "meal"], ate: ["eat", "food", "meal"], eaten: ["eat", "food", "meal"], food: ["meal", "eat"],
  breakfast: ["meal"], lunch: ["meal"], dinner: ["meal"], supper: ["meal"], live: ["lived", "home"], house: ["home", "insulae"],
  houses: ["home", "insulae"], fight: ["gladiator"], fighter: ["gladiator"], bath: ["baths", "thermae"], wash: ["baths"],
  race: ["chariot", "circus"], races: ["chariot", "circus"], money: ["coin", "denarius"], god: ["gods", "worship"],
  religion: ["gods", "worship"], language: ["latin"], speak: ["language", "latin"], emperor: ["augustus", "empire"],
  old: ["date", "dated", "century"], oldest: ["date", "century"], nervous: ["anxious", "relax"], anxious: ["nervous"],
  order: ["ordering"], ordering: ["order"], stars: ["star", "galaxy"], space: ["planet", "galaxy", "solar"], red: ["colour", "color"],
};

const stem = (w: string) => {
  for (const suffix of ["ing", "ed", "es", "s"]) if (w.endsWith(suffix) && w.length - suffix.length >= 3) return w.slice(0, -suffix.length);
  return w;
};

function terms(text: string, expand = false): Set<string> {
  const words = new Set((text.toLowerCase().match(/[a-z]{3,}/g) ?? []).filter((w) => !STOP.has(w)));
  if (expand) for (const w of [...words]) for (const s of SYNONYMS[w] ?? []) words.add(s);
  return new Set([...words].map(stem));
}

export function retrieve(world: WorldId, query: string, limit = 3): string[] {
  const chunks = world === "general_assistant" ? Object.values(KNOWLEDGE).flat() : KNOWLEDGE[world] ?? [];
  if (!chunks.length) return [];
  const wanted = terms(query, true);
  const chunkTerms = chunks.map((c) => terms(c));
  const frequency = new Map([...wanted].map((t) => [t, chunkTerms.filter((c) => c.has(t)).length]));
  return chunks
    .map((chunk, index) => {
      let score = 0;
      for (const t of wanted) if (chunkTerms[index].has(t)) score += (frequency.get(t) ?? 0) <= Math.max(2, chunks.length / 3) ? 1 : 0.5;
      return { chunk, index, score };
    })
    .filter((r) => r.score >= 2)
    .sort((a, b) => b.score - a.score || a.index - b.index)
    .slice(0, limit)
    .map((r) => r.chunk);
}

export interface Turn {
  role: "user" | "assistant";
  content: string;
}

export function systemPrompt(world: WorldId, guideId: GuideId, query: string, options: { visitorName?: string; focus?: string } = {}) {
  const w = worldById(world)!;
  const g = GUIDES[guideId];
  const references = retrieve(world, `${query} ${options.focus ?? ""}`);
  return [
    `You are ${g.name}, a fictional ${g.role} in Lumen, an educational 3D world. ${g.direction} Speaking style: ${g.manner}.`,
    `World: ${w.title}. ${w.facts}`,
    CONVERSATION_RULES,
    "Answer directly in 1-3 short sentences, at most 60 words, in natural spoken English. Never claim to be human. Admit uncertainty; never invent names, dates or sources.",
    "No emoji, lists, markdown, stage directions or JSON. Do not start with a greeting unless the visitor greets you.",
    references.length ? `When these verified notes cover the question, base the answer on them: ${JSON.stringify(references)}` : "",
    "When describing an exhibit, landmark or object, stay with the verified notes and do not add comparisons with other buildings, places or people.",
    options.focus ? `The visitor is looking at: ${options.focus}.` : "",
    options.visitorName ? `The visitor's name is ${options.visitorName}; use it only occasionally.` : "",
  ].filter(Boolean).join("\n");
}

export function offlineAnswer(world: WorldId, query: string, focus?: string): string {
  const hit = retrieve(world, `${query} ${focus ?? ""}`, 1)[0];
  if (hit) return hit;
  if (focus) {
    const w = worldById(world)!;
    const exhibit = w.exhibits.find((e) => e.name === focus);
    if (exhibit) return `${exhibit.name}: ${exhibit.detail}`;
  }
  const w = worldById(world)!;
  return `I can't generate a new answer in offline mode, but I can share what I know about ${w.title.replace(/^The /, "the ")}. Try one of these: ${w.suggestions.slice(0, 2).join(" or ")}`;
}
