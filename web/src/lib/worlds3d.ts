import type { WorldId } from "@/lib/content";

type V3 = [number, number, number];

export interface World3D {
  /** Primitive scene converted from the Unity project, and/or GLB set pieces. */
  scene?: string;
  props?: { url: string; pos: V3; rotY?: number; scale?: number }[];
  outdoor: boolean;
  sky: { top: string; horizon: string; ground: string };
  sun?: { color: string; intensity: number; dir: V3 };
  fog: { color: string; density: number };
  exposure: number;
  /** Camera while talking: slowly drifting establishing shot. */
  talk: { pos: V3; look: V3 };
  /** Where exploring starts. */
  spawn: { pos: V3; look: V3 };
  bounds: { min: [number, number]; max: [number, number] };
  /** Where the first guide waits in the world. */
  guide: { pos: V3; faceTo: V3 };
  /** Extra guides in the same world, by guide id. */
  guides?: Record<string, { pos: V3; faceTo: V3 }>;
  /** Which side of the guide the conversation camera stands on (1 = guide's left). */
  talkSide?: 1 | -1;
  /** Exhibit name (from content.ts) -> marker position. */
  hotspots: Record<string, V3>;
  /** Stand-ins for exhibits with no model in the scene. */
  standins?: "plinth" | "holo" | "portal";
  /** Simple walls the camera can't walk through: [x, z, radius]. */
  blockers?: [number, number, number][];
  /** Elliptical walls around the origin (x = a·e, z = b·e), solid for inner < e < outer except within the gap (degrees of the ellipse parameter). */
  rings?: { a: number; b: number; inner: number; outer: number; gap?: [number, number] }[];
  /** Raised floors (ellipses around the origin) the visitor's eye height follows. */
  floors?: { a: number; b: number; y: number }[];
  /** Fixed camera views for exhibits a default shot can't reach (inside a building, say).
   *  `walk` is where a walking visitor is taken instead, when `pos` isn't somewhere you can stand. */
  views?: Record<string, { pos: V3; look: V3; walk?: V3 }>;
  /** Converted scene parts to leave out, by object-name pattern. */
  hide?: string;
  /** Hand-built set pieces added to the converted scene. */
  setPieces?: "rome";
}

export const WORLDS_3D: Partial<Record<WorldId, World3D>> = {
  ancient_rome: {
    scene: "/worlds/ancient_rome.json",
    outdoor: true,
    sky: { top: "#5f86b8", horizon: "#f1c58f", ground: "#7a6448" },
    sun: { color: "#ffd3a0", intensity: 4.2, dir: [-0.41, -0.62, -0.68] },
    fog: { color: "#e2bf92", density: 0.007 },
    exposure: 1.0,
    talk: { pos: [6, 2.4, -27], look: [0, 4, 0] },
    spawn: { pos: [0, 1.65, -30], look: [0, 3, 0] },
    bounds: { min: [-40, -38], max: [40, 38] },
    // Both guides wait between the river landing and the amphitheatre, facing the
    // visitor, so the conversation camera sees the Colosseum behind them.
    guide: { pos: [2.3, 0, -20.6], faceTo: [-0.4, 0, -30] },
    guides: { lucius: { pos: [-2.7, 0, -21.2], faceTo: [0.6, 0, -30] } },
    // The amphitheatre: walk in through the north arch, along the aisle, onto the sand.
    rings: [
      { a: 12.8, b: 8.9, inner: 0.84, outer: 1.09, gap: [81, 99] },
      { a: 12.8, b: 8.9, inner: 0.43, outer: 0.84, gap: [84, 96] },
    ],
    floors: [{ a: 2.6, b: 1.9, y: 0.89 }],
    hide: "^Arcade_Shadow",
    setPieces: "rome",
    views: {
      // Talking: from the lowest seats. Walking: down on the sand, by the north gate.
      "Arena performance": { pos: [0, 4.9, -6.4], look: [0, 1.3, 0.4], walk: [0, 1.65, 3.4] },
      Aqueduct: { pos: [37, 1.9, 18], look: [45, 6.5, 2] },
    },
    hotspots: {
      "The Colosseum": [0, 7.5, -12],
      "The Forum": [0, 5.5, 15],
      "Market stalls": [17, 3.6, -22],
      Aqueduct: [45, 9, 4],
      "Arena performance": [0, 2.2, 0],
    },
  },
  cafe: {
    scene: "/worlds/cafe.json",
    outdoor: false,
    sky: { top: "#0b1020", horizon: "#1c2340", ground: "#0b0d14" },
    fog: { color: "#0a0e1c", density: 0.02 },
    exposure: 0.85,
    talk: { pos: [-3.5, 1.7, 4.8], look: [4.5, 1.1, -1.2] },
    spawn: { pos: [-1, 1.6, 5], look: [5, 1.2, -1] },
    bounds: { min: [-11, -5.5], max: [9.5, 13] },
    guide: { pos: [3.6, 0, -0.6], faceTo: [-1, 0, 4] },
    hotspots: {
      Espresso: [7.3, 1.9, -2],
      Cappuccino: [6.4, 1.7, -3.2],
      "Karak chai": [5.2, 1.7, -2.6],
      "Iced latte": [5.5, 1.7, -0.4],
      "Butter croissant": [5, 1.55, 0.9],
      "Chocolate brownie": [5, 1.55, 1.8],
    },
  },
  classroom: {
    scene: "/worlds/classroom.json",
    outdoor: false,
    sky: { top: "#141a33", horizon: "#232b52", ground: "#0e1124" },
    fog: { color: "#11162e", density: 0.015 },
    exposure: 0.9,
    standins: "holo",
    talk: { pos: [3.2, 1.75, 4.6], look: [-0.5, 1.4, -5] },
    spawn: { pos: [0, 1.6, 4.5], look: [0, 1.6, -5] },
    bounds: { min: [-7.4, -5.4], max: [7.4, 5.8] },
    guide: { pos: [-1.6, 0, -4.2], faceTo: [0, 0, 3] },
    hotspots: {
      "Solar System": [0, 1.55, -4.4],
      Atom: [-2.6, 1.6, -4.2],
      "Water molecule": [2.6, 1.6, -4.2],
      "Plant cell": [-5.4, 1.4, -1.5],
      DNA: [-5.4, 1.6, 2],
      "Human heart": [5.4, 1.4, -1.5],
      "Electric circuit": [5.4, 1.3, 2],
      Volcano: [0, 1.2, 0.6],
    },
  },
  museum: {
    props: [{ url: "/worlds/museum-courtyard.glb", pos: [0, 0, 0] }],
    outdoor: true,
    sky: { top: "#4a5d8a", horizon: "#e8c6a0", ground: "#6b5f52" },
    sun: { color: "#ffe2bc", intensity: 3, dir: [-0.5, -0.7, -0.5] },
    fog: { color: "#cdb9a2", density: 0.014 },
    exposure: 1.05,
    talk: { pos: [4.2, 2.2, -11], look: [0, 3, 0] },
    spawn: { pos: [0, 1.65, -11], look: [0, 2.4, 0] },
    bounds: { min: [-10, -11.5], max: [10, -0.5] },
    guide: { pos: [1.4, 0, -8.6], faceTo: [0, 0, -12] },
    hotspots: {
      "Rosetta Stone": [-6.5, 2.6, -3.2],
      "Antikythera Mechanism": [-2.2, 2.3, -3.2],
      "Terracotta Warrior": [2.2, 2.7, -3.2],
      "Sutton Hoo helmet": [6.5, 2.2, -3.2],
      "Venus de Milo": [-6.5, 2.7, -6.6],
      "Gutenberg press": [-2.2, 2.3, -6.6],
      "Greek amphora": [2.2, 2.4, -6.6],
      "Roman coin": [6.5, 2, -6.6],
    },
  },
  general_assistant: {
    props: [{ url: "/worlds/museum-courtyard.glb", pos: [0, 0, 0] }],
    outdoor: true,
    sky: { top: "#3a4f86", horizon: "#f0b98a", ground: "#5d5248" },
    sun: { color: "#ffd2a8", intensity: 2.8, dir: [0.5, -0.55, -0.6] },
    fog: { color: "#c9ad95", density: 0.014 },
    exposure: 1.05,
    talk: { pos: [-4.2, 2.2, -11], look: [0, 3, 0] },
    spawn: { pos: [0, 1.65, -11], look: [0, 2.4, 0] },
    bounds: { min: [-10, -11.5], max: [10, -0.5] },
    guide: { pos: [-1.2, 0, -7.4], faceTo: [0.5, 0, -12] },
    standins: "portal",
    hotspots: {
      "Ancient Rome": [-6.6, 2.9, -3.4],
      "The Museum": [-2.3, 2.9, -2.6],
      "The Classroom": [2.3, 2.9, -2.6],
      "The Café": [6.6, 2.9, -3.4],
    },
  },
};
