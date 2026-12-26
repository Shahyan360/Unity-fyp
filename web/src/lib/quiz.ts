import type { WorldId } from "@/lib/content";

/**
 * Three-question checks built only from the facts each world already states
 * (content.ts WORLD facts and exhibit details), so answers never depend on a model.
 */
export interface Question {
  q: string;
  options: string[];
  answer: number;
  why: string;
}

export const QUIZZES: Record<WorldId, Question[]> = {
  ancient_rome: [
    {
      q: "When did the real Colosseum open?",
      options: ["44 BC, under Julius Caesar", "AD 80, under Titus", "AD 312, under Constantine"],
      answer: 1,
      why: "The Flavian Amphitheatre opened in AD 80 under the emperor Titus.",
    },
    {
      q: "Roughly how many spectators could it seat?",
      options: ["About 5,000", "About 50,000", "About 500,000"],
      answer: 1,
      why: "Estimates put its capacity at roughly 50,000 people.",
    },
    {
      q: "How did aqueducts bring water into the city?",
      options: ["Steam pumps pushed it uphill", "Gravity, along channels with a gentle slope", "Workers carried it in jars"],
      answer: 1,
      why: "Aqueducts were gravity-fed: channels fell gently all the way from the spring to the city.",
    },
  ],
  museum: [
    {
      q: "Why is the Rosetta Stone so important?",
      options: ["It helped scholars read Egyptian hieroglyphs", "It is the oldest known stone tool", "It records the first Olympic Games"],
      answer: 0,
      why: "It carries the same decree in hieroglyphic, Demotic and Greek, which unlocked hieroglyphs.",
    },
    {
      q: "What did the Antikythera Mechanism model?",
      options: ["Ocean tides for sailors", "Astronomical cycles and eclipses", "The hours for a water clock"],
      answer: 1,
      why: "Its bronze gears modelled astronomical cycles, including the timing of eclipses.",
    },
    {
      q: "Which original is the oldest?",
      options: ["The Sutton Hoo helmet", "The Gutenberg press", "The Terracotta Warriors"],
      answer: 2,
      why: "The Terracotta Warriors date to the late 3rd century BCE; the helmet is 7th century CE and the press 15th century CE.",
    },
  ],
  classroom: [
    {
      q: "What is a water molecule made of?",
      options: ["Two hydrogen atoms and one oxygen atom", "One hydrogen atom and two oxygen atoms", "Two oxygen atoms"],
      answer: 0,
      why: "H₂O: two hydrogen atoms bonded to one oxygen atom, at about 104.5°.",
    },
    {
      q: "What does a plant cell have that an animal cell doesn't?",
      options: ["A nucleus", "A cell wall and chloroplasts", "A cell membrane"],
      answer: 1,
      why: "Both have a nucleus and membrane; plant cells add a cell wall, chloroplasts and a large vacuole.",
    },
    {
      q: "What does an electric circuit need for current to flow?",
      options: ["A closed loop", "A gap in the wire", "A magnet next to the battery"],
      answer: 0,
      why: "Current only flows around a complete, closed loop from the source through the load.",
    },
  ],
  cafe: [
    {
      q: "Which opening sounds friendly and clear?",
      options: ["“Cappuccino.”", "“Hi! Could I get a cappuccino, please?”", "Pointing at the menu without speaking"],
      answer: 1,
      why: "A greeting, the item and a please is short, polite and easy to understand.",
    },
    {
      q: "You didn't catch what was said. What's a good reply?",
      options: ["“Sorry, could you say that again?”", "Nod and hope for the best", "“What?!”"],
      answer: 0,
      why: "Asking politely for a repeat is normal and keeps the conversation going.",
    },
    {
      q: "On this café's menu, how much is a karak chai?",
      options: ["Rs 250", "Rs 420", "Rs 480"],
      answer: 0,
      why: "Karak chai is Rs 250 (practice prices; nothing is charged).",
    },
  ],
  general_assistant: [
    {
      q: "Where would you practise ordering a coffee?",
      options: ["The Museum", "The Café", "Ancient Rome"],
      answer: 1,
      why: "Maya meets you in the Café for relaxed conversation and ordering practice.",
    },
    {
      q: "Who guides you through the Classroom?",
      options: ["Professor Theo", "Orion", "Lucius"],
      answer: 0,
      why: "Professor Theo teaches with the Classroom's 3D science models.",
    },
    {
      q: "Where can you see a replica of the Rosetta Stone?",
      options: ["The Classroom", "Ancient Rome", "The Museum"],
      answer: 2,
      why: "The Museum's replica galleries, with Orion, include the Rosetta Stone.",
    },
  ],
};

const scoreKey = (world: WorldId) => `lumen.quiz.${world}`;

export function bestScore(world: WorldId): number | null {
  try {
    const v = Number(localStorage.getItem(scoreKey(world)));
    return Number.isFinite(v) && localStorage.getItem(scoreKey(world)) !== null ? v : null;
  } catch {
    return null;
  }
}

export function saveScore(world: WorldId, score: number) {
  try {
    const best = bestScore(world);
    if (best === null || score > best) localStorage.setItem(scoreKey(world), String(score));
  } catch {
    /* ignore */
  }
}
