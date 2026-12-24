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
  /** Where the guide waits in the world. */
  guide: { pos: V3; faceTo: V3 };
  /** Exhibit name (from content.ts) -> marker position. */
  hotspots: Record<string, V3>;
  /** Stand-ins for exhibits with no model in the scene. */
  standins?: "plinth" | "holo";
  /** Simple walls the camera can't walk through: [x, z, radius]. */
  blockers?: [number, number, number][];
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
    guide: { pos: [-2.6, 0, -23], faceTo: [0, 0, -30] },
    blockers: [[0, 0, 11.5]],
    hotspots: {
      "The Colosseum": [0, 7.5, -12],
      "The Forum": [0, 5.5, 15],
      "Market stalls": [8, 3.2, -10],
      Aqueduct: [20, 6, 17],
      "Arena performance": [0, 2, 0],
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
    guide: { pos: [-1.4, 0, -6], faceTo: [0, 0, -12] },
    hotspots: {},
  },
};
