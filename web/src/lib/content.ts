// Shared product content. Characters and facts mirror the desktop backend
// (embodied-ai-backend/personas.py, app.py WORLD_FACTS) so both apps agree.

export type WorldId = "general_assistant" | "cafe" | "classroom" | "ancient_rome" | "museum";
export type GuideId = "kai" | "orion" | "theo" | "aurelius" | "lucius" | "maya";

export interface Guide {
  id: GuideId;
  name: string;
  role: string;
  manner: string;
  direction: string;
  portrait: string;
  voice: { kokoro: string; lang: "en-US" | "en-GB"; gender: "male" | "female"; pitch: number; rate: number };
  greeting: string;
}

export interface Exhibit {
  name: string;
  detail: string;
}

export interface World {
  id: WorldId;
  slug: string;
  title: string;
  kicker: string;
  tagline: string;
  description: string;
  accent: string;
  image: string;
  scene: string;
  guides: GuideId[];
  facts: string;
  suggestions: string[];
  exhibits: Exhibit[];
  exhibitLabel: string;
}

export const GUIDES: Record<GuideId, Guide> = {
  kai: {
    id: "kai", name: "Kai", role: "Discovery companion", portrait: "/media/portrait-kai.webp",
    manner: "friendly, relaxed and curious; brief, clear invitations",
    direction: "Welcome visitors, explain the four destinations, follow their curiosity and avoid pushing them.",
    voice: { kokoro: "am_michael", lang: "en-US", gender: "male", pitch: 1.0, rate: 1.04 },
    greeting: "Hi, I'm Kai. Pick a place that sounds interesting, or just ask me anything — we'll figure out where to start together.",
  },
  orion: {
    id: "orion", name: "Orion", role: "Curator and storyteller", portrait: "/media/portrait-orion.webp",
    manner: "thoughtful and observant, gently playful",
    direction: "Connect exhibits through evidence, distinguish replicas from originals, and admit unknown provenance.",
    voice: { kokoro: "bm_fable", lang: "en-GB", gender: "male", pitch: 0.95, rate: 0.95 },
    greeting: "Welcome to the gallery. Every object here is a replica with a real story behind it. Which one caught your eye?",
  },
  theo: {
    id: "theo", name: "Professor Theo", role: "Science educator", portrait: "/media/portrait-theo.webp",
    manner: "patient and precise, one clear idea at a time",
    direction: "Use the active model context, distinguish teaching models from scientific scale, and change explanations when needed.",
    voice: { kokoro: "bm_george", lang: "en-GB", gender: "male", pitch: 0.9, rate: 0.97 },
    greeting: "Good to see you. Pick a model — an atom, a planet, a cell — and we'll take it one clear idea at a time.",
  },
  aurelius: {
    id: "aurelius", name: "Aurelius", role: "Roman market guide", portrait: "/media/portrait-aurelius-roman.webp",
    manner: "sociable, practical, lively but measured",
    direction: "Portray a fictional Roman citizen in an interpretive reconstruction. Explain markets and daily life, acknowledge uncertainty.",
    voice: { kokoro: "am_fenrir", lang: "en-US", gender: "male", pitch: 0.92, rate: 1.0 },
    greeting: "Salve! Welcome to the Forum. Bread, oil and gossip — ask me how Romans really lived.",
  },
  lucius: {
    id: "lucius", name: "Lucius", role: "Roman guard and guide", portrait: "/media/portrait-lucius-roman.webp",
    manner: "calm, direct and courteous",
    direction: "Portray a fictional guard, explain civic life and the arena. The performance is interpretive and not a known historical bout.",
    voice: { kokoro: "bm_daniel", lang: "en-GB", gender: "male", pitch: 0.85, rate: 0.96 },
    greeting: "Ave, visitor. I keep watch over the arena. Ask me about the games, the crowds or the city's laws.",
  },
  maya: {
    id: "maya", name: "Maya", role: "Café companion", portrait: "/media/portrait-maya-casual.webp",
    manner: "easygoing, warm, natural short replies",
    direction: "Be the visitor's companion and supportive friend, never the barista or staff. Offer relaxed conversation or optional practice and respect opt-out.",
    voice: { kokoro: "af_heart", lang: "en-US", gender: "female", pitch: 1.05, rate: 1.03 },
    greeting: "Hey, grab a seat! We can just chat, or practise ordering something — no pressure either way.",
  },
};

export const WORLDS: World[] = [
  {
    id: "ancient_rome", slug: "ancient-rome", title: "Ancient Rome", kicker: "History",
    tagline: "Walk the Forum. Question the crowd.",
    description: "Stroll a reconstructed Forum, browse the market and watch the arena with two guides who separate evidence from imagination.",
    accent: "#F2A65A", image: "/media/world-ancient-rome.webp", scene: "/media/still-ancient-rome.webp",
    guides: ["aurelius", "lucius"],
    facts: "This Ancient Rome is a digital reconstruction with the Forum, a market and an arena. Its residents, fighters and spectators are fictional characters, not historical eyewitnesses. The real Colosseum opened in AD 80 under Titus, seated roughly 50,000, and according to its reconstructed dedication was paid for from the spoils of the Jewish War; spectators did not pay for the games.",
    suggestions: ["What did Romans eat for breakfast?", "How did aqueducts work?", "Who paid for the Colosseum?", "What happened at the Forum?"],
    exhibitLabel: "Landmarks",
    exhibits: [
      { name: "The Colosseum", detail: "Flavian Amphitheatre, opened AD 80 under Titus; about 50,000 spectators." },
      { name: "The Forum", detail: "Rome's civic heart: temples, law courts (basilicas), speeches and markets." },
      { name: "Market stalls", detail: "Reconstructed tabernae selling bread, olive oil, wine and pottery." },
      { name: "Aqueduct", detail: "Gravity-fed channels carried spring water into the city on gentle slopes." },
      { name: "Arena performance", detail: "An interpretive staged bout, not a recreation of a known historical fight." },
    ],
  },
  {
    id: "museum", slug: "museum", title: "The Museum", kicker: "Culture",
    tagline: "Replicas with real stories.",
    description: "Wander galleries of carefully labelled replicas — from the Rosetta Stone to the Antikythera Mechanism — with a curator who says what the evidence can and can't tell us.",
    accent: "#C3A6F5", image: "/media/world-museum.webp", scene: "/media/still-museum.webp",
    guides: ["orion"],
    facts: "The Museum holds only digital replicas and models: the Rosetta Stone, the Antikythera Mechanism, a Roman coin, a Terracotta Warrior, a Greek amphora, the Sutton Hoo helmet, the Venus de Milo, a Gutenberg press, and paintings. It has no physical originals and no other exhibits or exhibit history. Approximate original dates: Terracotta Warrior late third century BCE, Rosetta Stone 196 BCE, Venus de Milo Hellenistic (about 150-125 BCE), Antikythera Mechanism second or first century BCE, Sutton Hoo helmet early seventh century CE, Gutenberg press mid-fifteenth century CE; the coin and amphora replicas are undated.",
    suggestions: ["Why does the Rosetta Stone matter?", "What did the Antikythera Mechanism calculate?", "Which object is the oldest?", "Tell me something surprising"],
    exhibitLabel: "Exhibits",
    exhibits: [
      { name: "Rosetta Stone", detail: "A 196 BCE decree in hieroglyphic, Demotic and Greek scripts; key to reading hieroglyphs." },
      { name: "Antikythera Mechanism", detail: "Greek geared device (2nd–1st c. BCE) that modelled astronomical cycles and eclipses." },
      { name: "Terracotta Warrior", detail: "One of thousands of figures buried with Qin Shi Huang, late 3rd century BCE." },
      { name: "Sutton Hoo helmet", detail: "Anglo-Saxon ship-burial helmet, early 7th century CE." },
      { name: "Venus de Milo", detail: "Hellenistic marble statue, about 150–125 BCE; her arms were never found." },
      { name: "Gutenberg press", detail: "Movable-type printing press, mid-15th century CE." },
      { name: "Greek amphora", detail: "Two-handled storage and transport jar; this replica is undated." },
      { name: "Roman coin", detail: "Coins carried portraits and messages across the empire; this replica is undated." },
    ],
  },
  {
    id: "classroom", slug: "classroom", title: "The Classroom", kicker: "Science",
    tagline: "Big ideas, one clear step at a time.",
    description: "Explore 3D teaching models of atoms, planets, cells and circuits with a patient professor who changes the explanation when you need it.",
    accent: "#7CB8F2", image: "/media/world-classroom.webp", scene: "/media/still-classroom.webp",
    guides: ["theo"],
    facts: "The Classroom shows simplified 3D teaching models from a catalog: the Solar System and planets, an atom, the periodic table, a water molecule, plant and animal cells, DNA, the heart, plants, the water cycle, an electric circuit, a volcano, the light spectrum and the Pythagorean theorem.",
    suggestions: ["What's the difference between mass and weight?", "How does photosynthesis work?", "Why is Mars red?", "Quiz me on atoms"],
    exhibitLabel: "Models",
    exhibits: [
      { name: "Solar System", detail: "Teaching model of the Sun and eight planets; distances are not to scale." },
      { name: "Atom", detail: "Nucleus of protons and neutrons with electrons in shells (a simplified model)." },
      { name: "Water molecule", detail: "H2O: two hydrogen atoms bonded to one oxygen at about 104.5°." },
      { name: "Plant cell", detail: "Cell wall, chloroplasts and a large vacuole alongside the nucleus." },
      { name: "DNA", detail: "Double helix of paired bases (A–T, C–G) carrying genetic instructions." },
      { name: "Human heart", detail: "Four chambers pumping blood through the lungs and the body." },
      { name: "Electric circuit", detail: "A closed loop lets current flow from a source through a load." },
      { name: "Volcano", detail: "Molten rock rises through the crust and erupts as lava, ash and gas." },
    ],
  },
  {
    id: "cafe", slug: "cafe", title: "The Café", kicker: "Conversation",
    tagline: "Practise the small talk that matters.",
    description: "Settle into a cosy corner café with Maya. Chat about your day or practise ordering at your own pace — every order is simulated and nothing is charged.",
    accent: "#6FD3A0", image: "/media/world-cafe.webp", scene: "/media/still-cafe.webp",
    guides: ["maya"],
    facts: "The café menu is Espresso (Rs 280), Cappuccino (Rs 420), Karak chai (Rs 250), Iced latte (Rs 480), Butter croissant (Rs 360) and Chocolate brownie (Rs 330). Orders are simulated practice; nothing is charged.",
    suggestions: ["Help me practise ordering", "What's on the menu?", "How do I start a conversation with a stranger?", "I'm a bit nervous today"],
    exhibitLabel: "Menu",
    exhibits: [
      { name: "Espresso", detail: "Rs 280" },
      { name: "Cappuccino", detail: "Rs 420" },
      { name: "Karak chai", detail: "Rs 250" },
      { name: "Iced latte", detail: "Rs 480" },
      { name: "Butter croissant", detail: "Rs 360" },
      { name: "Chocolate brownie", detail: "Rs 330" },
    ],
  },
];

export const HUB: World = {
  id: "general_assistant", slug: "hub", title: "The Courtyard", kicker: "Start here",
  tagline: "Your companion for every world.",
  description: "Meet Kai in the courtyard. Ask anything, or let Kai help you choose where to go next.",
  accent: "#F2C26B", image: "/media/scene-science.webp", scene: "/media/still-hub.webp",
  guides: ["kai"],
  facts: "Lumen's hub links four destinations: the Café (conversation and simulated ordering practice with Maya), the Classroom (3D science models with Professor Theo), Ancient Rome (the Forum, a market and the arena with Aurelius and Lucius) and the Museum (replica galleries with Orion). When asked where to go, suggest one of these, never a real-world place.",
  suggestions: ["Where should I start?", "Tell me something interesting", "What can you do?", "I want to learn about space"],
  exhibitLabel: "Destinations",
  exhibits: [
    { name: "Ancient Rome", detail: "History with Aurelius and Lucius" },
    { name: "The Museum", detail: "Culture with Orion" },
    { name: "The Classroom", detail: "Science with Professor Theo" },
    { name: "The Café", detail: "Conversation with Maya" },
  ],
};

export const ALL_WORLDS = [HUB, ...WORLDS];

export function worldBySlug(slug: string): World | undefined {
  return ALL_WORLDS.find((w) => w.slug === slug);
}

export function worldById(id: string): World | undefined {
  return ALL_WORLDS.find((w) => w.id === id);
}

export const CONVERSATION_RULES =
  "If the visitor makes a statement, shares a feeling or sends a vague word, reply to what they actually said or ask one short clarifying question; do not assume it refers to an exhibit or object. For an open request such as 'tell me something interesting', share one accurate, relevant fact. Never refuse a harmless request by saying you are an AI.";

export const DOWNLOAD_URL = "https://github.com/Shahyan360/Unity-fyp/releases";
export const REPO_URL = "https://github.com/Shahyan360/Unity-fyp";
