import { ALL_WORLDS, type World, type WorldId } from "@/lib/content";

const PLACES: { id: WorldId; words: RegExp }[] = [
  { id: "ancient_rome", words: /\b(ancient\s+)?rome\b|\broman\b|\bcolosseum\b|\bforum\b|\barena\b/ },
  { id: "museum", words: /\bmuseum\b|\bgaller(y|ies)\b/ },
  { id: "classroom", words: /\bclass\s?room\b|\bscience\b|\blab\b|\bprofessor\b/ },
  { id: "cafe", words: /\bcaf[eé]\b|\bcoffee\s*shop\b|\bcoffee\b/ },
  { id: "general_assistant", words: /\bcourtyard\b|\bhub\b|\bstart\b|\bhome\b|\bportals?\b/ },
];

const MOVE = /\b(take|bring|send|teleport|transport|walk|lead)\s+(me|us)\b|\b(go|head|travel|move|jump)\s+(to|into|back|over)\b|\b(let'?s|can we|could we|i want to|i'd like to|i wanna)\s+(go|visit|see|head|travel)\b|\b(open|enter|visit)\s+(the\s+)?(ancient\s+)?(rome|museum|class\s?room|caf[eé]|courtyard|hub)\b|\bback\s+to\s+the\s+(courtyard|hub|start|portals?)\b/;

/**
 * Recognises a clear request to travel to another world ("take me to Rome",
 * "let's visit the museum"). Questions *about* a place are left to the guide.
 */
export function travelRequest(query: string, here: WorldId): { world: World; already: boolean } | null {
  const q = query.toLowerCase().replace(/[’]/g, "'");
  if (!MOVE.test(q)) return null;
  if (/^(what|why|how|when|who|did|does|is|are|was|were)\b/.test(q) && !/\b(take|bring)\s+me\b/.test(q)) return null;
  const hit = PLACES.find((p) => p.words.test(q));
  if (!hit) return null;
  const world = ALL_WORLDS.find((w) => w.id === hit.id);
  return world ? { world, already: world.id === here } : null;
}
