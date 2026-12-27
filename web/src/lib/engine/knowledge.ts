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
  order: ["ordering"], ordering: ["order"], practise: ["practice"], practice: ["practise"], stranger: ["small", "talk"], chat: ["talk", "conversation"], stars: ["star", "galaxy"], space: ["planet", "galaxy", "solar"], red: ["colour", "color"],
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

function ranked(world: WorldId, query: string, minScore = 2) {
  const chunks = world === "general_assistant" ? Object.values(KNOWLEDGE).flat() : KNOWLEDGE[world] ?? [];
  if (!chunks.length) return [];
  const wanted = terms(query, true);
  const chunkTerms = chunks.map((c) => terms(c));
  const frequency = new Map([...wanted].map((t) => [t, chunkTerms.filter((c) => c.has(t)).length]));
  return chunks
    .map((chunk, index) => {
      let score = 0;
      const matched: string[] = [];
      for (const t of wanted) if (chunkTerms[index].has(t)) {
        matched.push(t);
        score += (frequency.get(t) ?? 0) <= Math.max(2, chunks.length / 3) ? 1 : 0.5;
      }
      return { chunk, index, score, at: firstMention(chunk, matched) };
    })
    .filter((r) => r.score >= minScore)
    .sort((a, b) => b.score - a.score || a.index - b.index);
}

export function retrieve(world: WorldId, query: string, limit = 3, minScore = 2): string[] {
  return ranked(world, query, minScore).slice(0, limit).map((r) => r.chunk);
}

/**
 * Notes for a model's instructions. A question about one well-covered subject ("Who paid for the
 * Colosseum?") shares only one strong word with its note, so when nothing scores 2 the two best
 * notes scoring 1 are used. The model is told to rely on notes only when they cover the question.
 */
function notesFor(world: WorldId, query: string, limit = 3): string[] {
  const strict = retrieve(world, query, limit);
  return strict.length ? strict : retrieve(world, query, Math.min(limit, 2), 1);
}

/**
 * How directly a note is about the terms, lower is better: "Karak chai is…" (a definition) beats a
 * note that opens with the subject, which beats one that mentions it in passing.
 */
function firstMention(text: string, matched: string[]) {
  const lower = text.toLowerCase();
  let best = 999;
  for (const t of matched) {
    const definition = lower.search(new RegExp(`\\b${t}\\w*\\s+(is|are|was|were)\\b`));
    if (definition >= 0) best = Math.min(best, definition - 1000);
    const k = lower.indexOf(t);
    if (k >= 0) best = Math.min(best, k);
  }
  return best;
}

/** The single best note: the top score, and among equal scores the note that starts with the subject. */
function bestNote(world: WorldId, query: string): string | undefined {
  const all = ranked(world, query);
  return all.filter((r) => r.score === all[0]?.score).sort((a, b) => a.at - b.at || a.index - b.index)[0]?.chunk;
}

export interface Turn {
  role: "user" | "assistant";
  content: string;
}

export function systemPrompt(world: WorldId, guideId: GuideId, query: string, options: { visitorName?: string; focus?: string; previous?: string } = {}) {
  const w = worldById(world)!;
  const g = GUIDES[guideId];
  // A follow-up such as "Who found it?" names nothing itself: notes found with the previous
  // question come first. Otherwise the previous question is used only when nothing matched.
  const asked = `${query} ${options.focus ?? ""}`;
  const strict = retrieve(world, asked);
  const followUp = Boolean(options.previous) && /\b(it|its|they|them|their|that|this|these|those|there|he|she|him|her|his)\b/i.test(query);
  const withPrevious = options.previous && (followUp || !strict.length) ? notesFor(world, `${query} ${options.previous}`, 2) : [];
  const own = strict.length || withPrevious.length ? strict : notesFor(world, asked);
  const references = [...new Set([...withPrevious, ...own])].slice(0, 3);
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

/**
 * The best verified note for a question, for Knowledge mode, in this order: café prices; a strong
 * note match; the same with the visitor's previous question added, since a follow-up such as
 * "how many people could it hold?" names nothing itself; the landmark "it" refers to; questions
 * about the Courtyard itself; a looser one-word match inside a world; the exhibit being looked
 * at; a random note for "tell me something interesting"; and last, other questions to try.
 */
export function offlineAnswer(world: WorldId, query: string, focus?: string, previous?: string): string {
  const w = worldById(world)!;
  const lower = query.toLowerCase();
  // Prices live in the café's world facts rather than in a note.
  if (world === "cafe" && /\b(how much|price|prices|cost|costs|expensive|cheap)\b/.test(lower)) {
    const item = w.exhibits.find((e) => lower.includes(e.name.toLowerCase()));
    return item
      ? `${item.name} is ${item.detail} on this menu. Orders here are simulated practice, so nothing is charged.`
      : w.facts;
  }
  const hit = bestNote(world, `${query} ${focus ?? ""}`) ?? (previous ? bestNote(world, `${query} ${previous}`) : undefined);
  if (hit) return hit;
  // "it", "they", "there"… after a question about a landmark: answer about that landmark.
  const topic = !focus && previous && /\b(it|its|they|them|their|that|there|this|these|those)\b/i.test(query)
    ? w.exhibits.find((e) => previous.toLowerCase().includes(e.name.toLowerCase().replace(/^the /, "")))
    : undefined;
  if (topic) return bestNote(world, `${query} ${topic.name} ${topic.detail}`) ?? `${topic.name}: ${topic.detail}`;

  const notes = world === "general_assistant" ? Object.values(KNOWLEDGE).flat() : KNOWLEDGE[world] ?? [];
  // Questions about the experience itself, which no note covers.
  if (world === "general_assistant") {
    if (/\b(where|which world)\b.*\b(start|begin|first|go)\b/.test(lower)) {
      const choices = w.exhibits.map((e, i) =>
        `${i === w.exhibits.length - 1 ? "or " : ""}${i ? e.name.replace(/^The /, "the ") : e.name} for ${e.detail.charAt(0).toLowerCase()}${e.detail.slice(1)}`);
      return `Pick any portal: ${choices.join(", ")}. If you're not sure, Ancient Rome is a lively first stop.`;
    }
    if (/\b(what can you do|who are you|what is this|how does this work)\b/.test(lower))
      return "I'm Kai, your guide in the Courtyard. I can help you choose a world, and every world has its own guide to ask about what you see there. Right now I'm answering from verified notes, so I can share facts but not chat freely.";
  }
  if (world === "cafe" && /\bpractis|practic|\border(ing)?\b/.test(lower) && !/\bmenu\b/.test(lower)) {
    const phrases = notes.find((n) => n.startsWith("Ordering phrases"));
    if (phrases) return `${phrases} On the menu today: ${w.exhibits.map((e) => e.name).join(", ")}. Nothing is charged.`;
  }
  // The Courtyard draws on every world's notes, where one shared word is too weak a link.
  const near = world === "general_assistant" ? undefined : closest(notes, w.facts, `${query} ${focus ?? ""}`);
  if (near) return near;
  if (focus) {
    const exhibit = w.exhibits.find((e) => e.name === focus);
    if (exhibit) return `${exhibit.name}: ${exhibit.detail}`;
  }
  if (/\b(interesting|surprising|surprise|fun fact|random fact|amazing|cool fact)\b/.test(lower) && notes.length)
    return notes[Math.floor(Math.random() * notes.length)];
  const others = w.suggestions.filter((s) => s.toLowerCase() !== lower.trim()).slice(0, 2);
  return `I can't generate a new answer in offline mode, but I can share what I know about ${w.title.replace(/^The /, "the ")}. Try ${others.length > 1 ? "one of these" : "this"}: ${others.join(" or ")}`;
}

/**
 * A looser match for short questions that hinge on one distinctive word ("How does photosynthesis
 * work?", "What's on the menu?"): any shared term that appears in at most three of the notes and
 * world facts counts, and a note that opens with the term (a definition) wins a tie.
 */
function closest(notes: string[], facts: string, query: string): string | undefined {
  const wanted = terms(query, true);
  if (!wanted.size || wanted.size > 4) return undefined;
  const sentences = facts.split(/(?<=[.!?])\s+(?=[A-Z])/).filter((s) => !/^when asked|\bnever\b/i.test(s));
  const candidates = [...notes, ...sentences];
  const candidateTerms = candidates.map((c) => terms(c));
  const rare = [...wanted].filter((t) => { const n = candidateTerms.filter((c) => c.has(t)).length; return n > 0 && n <= 3; });
  if (!rare.length) return undefined;
  const ranked = candidates
    .map((text, i) => {
      const matched = rare.filter((t) => candidateTerms[i].has(t));
      return { text, score: matched.length, at: firstMention(text, matched) };
    })
    .filter((r) => r.score > 0)
    .sort((a, b) => b.score - a.score || a.at - b.at);
  return ranked[0]?.text;
}
