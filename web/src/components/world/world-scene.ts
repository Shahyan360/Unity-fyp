import * as THREE from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js";
import { loadModel, rigGuide, type GuideRig } from "@/components/guide/avatar-scene";
import { romeSetPieces, type SetPiece } from "./set-pieces";
import { guideModel } from "@/lib/guide-assets";
import { isSoftwareContext, knownSoftware, rememberSoftware } from "@/lib/gpu";
import type { World3D } from "@/lib/worlds3d";

export type WorldMode = "talk" | "explore";

/** Screen area covered by the interface, in CSS pixels, so the camera frames around it. */
export interface Insets {
  right: number;
  bottom: number;
  /** Header and other top controls. */
  top?: number;
}

/** The part of the screen the interface leaves free, as fractions, plus its centre in NDC. */
function freeArea(w: number, h: number, ins: Insets) {
  const top = ins.top ?? 0;
  const freeW = THREE.MathUtils.clamp(1 - ins.right / w, 0.4, 1);
  const freeH = THREE.MathUtils.clamp(1 - (ins.bottom + top) / h, 0.3, 1);
  return { freeW, freeH, ndcX: freeW - 1, ndcY: THREE.MathUtils.clamp((ins.bottom - top) / h, -0.7, 0.7) };
}

export interface WorldOptions {
  config: World3D;
  accent: string;
  /** Guide ids standing in this world; the first uses `config.guide`. */
  guides: string[];
  active: string;
  /** Exhibits to mark in the world, in display order. */
  exhibits: { name: string; accent?: string }[];
  level: () => number;
  listening: () => boolean;
  thinking: () => boolean;
  reducedMotion: () => boolean;
  insets: () => Insets;
  onHotspot: (name: string) => void;
  /** The marked exhibit nearest the centre of view while exploring. */
  onGaze?: (name: string | null) => void;
  onProgress?: (fraction: number, label: string) => void;
  onReady: () => void;
}

export interface WorldStats {
  calls: number;
  triangles: number;
  geometries: number;
  textures: number;
}

export interface WorldHandle {
  setMode: (mode: WorldMode) => void;
  setActive: (id: string) => void;
  /** Turns the camera to an exhibit (talk mode) or walks toward it (explore mode). */
  showExhibit: (name: string) => void;
  showGuide: () => void;
  /** JPEG data URL of the current view, without interface markers. */
  capture: () => string | null;
  stats: () => WorldStats;
  /** Pins the camera (QA screenshots and stills); `release` returns control. */
  peek: (pos: number[], look: number[], fov?: number) => void;
  release: () => void;
  /** The walking position and heading (QA). */
  where: () => { eye: number[]; yaw: number; camera: number[]; quality: number; software: boolean };
  dispose: () => void;
}

interface SceneJson {
  materials: { name: string; color: number[]; opacity: number; metal: number; rough: number; emissive: number[] }[];
  groups: { mesh: string; mat: number; m: number[] }[];
  lights: { type: string; color: number[]; intensity: number; range: number; pos: number[] }[];
  /** Object names with their positions (rounded to 1 cm), in scene order. */
  names?: [string, number, number, number][];
}

/** Matches converted instances to hidden object names by position. */
function hiddenParts(data: SceneJson, pattern?: string) {
  if (!pattern || !data.names) return () => false;
  const re = new RegExp(pattern);
  const buckets = new Map<string, number[][]>();
  for (const [name, x, y, z] of data.names) {
    if (!re.test(name)) continue;
    const k = `${Math.floor(x * 2)}|${Math.floor(z * 2)}`;
    (buckets.get(k) ?? buckets.set(k, []).get(k)!).push([x, y, z]);
  }
  return (x: number, y: number, z: number) => {
    const bx = Math.floor(x * 2);
    const bz = Math.floor(z * 2);
    for (let i = -1; i <= 1; i++)
      for (let j = -1; j <= 1; j++)
        for (const p of buckets.get(`${bx + i}|${bz + j}`) ?? []) if (Math.abs(p[0] - x) < 0.012 && Math.abs(p[1] - y) < 0.012 && Math.abs(p[2] - z) < 0.012) return true;
    return false;
  };
}

interface PlacedGuide {
  id: string;
  rig: GuideRig | null;
  home: THREE.Vector3;
  bodyYaw: number;
  turning: boolean;
}

interface Shot {
  pos: THREE.Vector3;
  look: THREE.Vector3;
  fov: number;
}

const Y = new THREE.Vector3(0, 1, 0);
const v3 = (a: number[]) => new THREE.Vector3(a[0], a[1], a[2]);
const ease = (t: number) => (t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2);
const wrap = (a: number) => Math.atan2(Math.sin(a), Math.cos(a));

/**
 * True when WebGL runs on the CPU (SwiftShader, llvmpipe, Microsoft Basic Render): no usable GPU.
 * Uses the answer remembered in this browser; only a first visit pays for a throwaway context.
 */
function softwareRenderer() {
  const known = knownSoftware();
  if (known !== null) return known;
  try {
    const gl = document.createElement("canvas").getContext("webgl2") ?? document.createElement("canvas").getContext("webgl");
    if (!gl) return false;
    const software = isSoftwareContext(gl);
    gl.getExtension("WEBGL_lose_context")?.loseContext();
    return software;
  } catch {
    return false;
  }
}

function primitive(kind: string): THREE.BufferGeometry {
  switch (kind) {
    case "cylinder": return new THREE.CylinderGeometry(0.5, 0.5, 2, 20);
    case "sphere": return new THREE.SphereGeometry(0.5, 20, 14);
    case "capsule": return new THREE.CapsuleGeometry(0.5, 1, 6, 14);
    case "plane": return new THREE.PlaneGeometry(10, 10).rotateX(-Math.PI / 2);
    case "quad": return new THREE.PlaneGeometry(1, 1);
    default: return new THREE.BoxGeometry(1, 1, 1);
  }
}

function skyDome(sky: World3D["sky"]) {
  const material = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    fog: false,
    uniforms: { top: { value: new THREE.Color(sky.top) }, horizon: { value: new THREE.Color(sky.horizon) }, ground: { value: new THREE.Color(sky.ground) } },
    vertexShader: "varying vec3 vDir; void main(){ vDir = normalize(position); gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }",
    fragmentShader: `uniform vec3 top; uniform vec3 horizon; uniform vec3 ground; varying vec3 vDir;
      void main(){ float h = vDir.y; vec3 c = h > 0.0 ? mix(horizon, top, pow(min(1.0, h * 1.6), 0.7)) : mix(horizon, ground, min(1.0, -h * 5.0));
      gl_FragColor = vec4(c, 1.0);
      #include <colorspace_fragment>
      }`,
  });
  const mesh = new THREE.Mesh(new THREE.SphereGeometry(400, 32, 16), material);
  mesh.renderOrder = -1;
  return mesh;
}

/** Soft round shadow that grounds a character where real shadows are off. */
function contactShadow() {
  const c = document.createElement("canvas");
  c.width = c.height = 128;
  const g = c.getContext("2d")!;
  const gradient = g.createRadialGradient(64, 64, 4, 64, 64, 62);
  gradient.addColorStop(0, "rgba(0,0,0,0.62)");
  gradient.addColorStop(0.55, "rgba(0,0,0,0.28)");
  gradient.addColorStop(1, "rgba(0,0,0,0)");
  g.fillStyle = gradient;
  g.fillRect(0, 0, 128, 128);
  const texture = new THREE.CanvasTexture(c);
  const mesh = new THREE.Mesh(
    new THREE.PlaneGeometry(1.15, 0.95).rotateX(-Math.PI / 2),
    new THREE.MeshBasicMaterial({ map: texture, transparent: true, depthWrite: false, toneMapped: false, fog: false }),
  );
  mesh.position.y = 0.012;
  mesh.renderOrder = 1;
  return mesh;
}

/** Plinth with a simple sculpted stand-in, for exhibits that have no model. */
function plinth(name: string, accent: THREE.Color) {
  const group = new THREE.Group();
  const stone = new THREE.MeshStandardMaterial({ color: "#d8cfc0", roughness: 0.55 });
  const bronze = new THREE.MeshStandardMaterial({ color: "#a27b4c", roughness: 0.35, metalness: 0.85 });
  const dark = new THREE.MeshStandardMaterial({ color: "#2f2c2a", roughness: 0.6 });
  const marble = new THREE.MeshStandardMaterial({ color: "#f1ece4", roughness: 0.3 });
  const terracotta = new THREE.MeshStandardMaterial({ color: "#9c5a3c", roughness: 0.7 });
  const base = new THREE.Mesh(new THREE.BoxGeometry(1.1, 1, 1.1), stone);
  base.position.y = 0.5;
  group.add(base);
  const top = new THREE.Mesh(new THREE.BoxGeometry(1.25, 0.08, 1.25), stone);
  top.position.y = 1.04;
  group.add(top);
  const add = (geometry: THREE.BufferGeometry, material: THREE.Material, y: number, rot?: [number, number, number]) => {
    const m = new THREE.Mesh(geometry, material);
    m.position.y = y;
    if (rot) m.rotation.set(...rot);
    group.add(m);
    return m;
  };
  const n = name.toLowerCase();
  if (n.includes("rosetta")) add(new THREE.BoxGeometry(0.62, 0.95, 0.22), dark, 1.56);
  else if (n.includes("antikythera")) {
    add(new THREE.TorusGeometry(0.28, 0.05, 10, 40), bronze, 1.5);
    add(new THREE.CylinderGeometry(0.16, 0.16, 0.04, 24), bronze, 1.5, [Math.PI / 2, 0, 0]);
  } else if (n.includes("coin")) add(new THREE.CylinderGeometry(0.22, 0.22, 0.04, 40), bronze, 1.35, [Math.PI / 2.4, 0, 0]);
  else if (n.includes("amphora")) {
    const pts = [[0, 0], [0.08, 0], [0.12, 0.05], [0.24, 0.3], [0.26, 0.45], [0.2, 0.62], [0.09, 0.72], [0.08, 0.86], [0.11, 0.9]].map(([x, y]) => new THREE.Vector2(x, y));
    add(new THREE.LatheGeometry(pts, 32), terracotta, 1.08);
  } else if (n.includes("helmet")) {
    add(new THREE.SphereGeometry(0.26, 24, 16, 0, Math.PI * 2, 0, Math.PI / 1.7), bronze, 1.4);
    add(new THREE.BoxGeometry(0.3, 0.22, 0.05), bronze, 1.33).position.z = 0.22;
  } else if (n.includes("warrior") || n.includes("venus")) {
    const material = n.includes("venus") ? marble : terracotta;
    add(new THREE.CapsuleGeometry(0.17, 0.75, 6, 16), material, 1.62);
    add(new THREE.SphereGeometry(0.12, 18, 12), material, 2.2);
  } else if (n.includes("press")) {
    add(new THREE.BoxGeometry(0.6, 0.5, 0.45), new THREE.MeshStandardMaterial({ color: "#5b3f28", roughness: 0.8 }), 1.33);
    add(new THREE.CylinderGeometry(0.03, 0.03, 0.6, 8), bronze, 1.8);
  } else add(new THREE.IcosahedronGeometry(0.22, 1), new THREE.MeshStandardMaterial({ color: accent, emissive: accent, emissiveIntensity: 0.4, roughness: 0.3 }), 1.45);
  group.traverse((o) => ((o as THREE.Mesh).isMesh && ((o.castShadow = true), (o.receiveShadow = true))));
  return group;
}

/** Small glowing teaching models for the classroom. */
function hologram(name: string, accent: THREE.Color) {
  const g = new THREE.Group();
  const glow = (color: THREE.ColorRepresentation, strength = 0.8) => new THREE.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: strength, roughness: 0.35 });
  const ball = (r: number, color: THREE.ColorRepresentation, x = 0, y = 0, z = 0, strength = 0.8) => {
    const m = new THREE.Mesh(new THREE.SphereGeometry(r, 20, 14), glow(color, strength));
    m.position.set(x, y, z);
    g.add(m);
    return m;
  };
  const ring = (r: number, color: THREE.ColorRepresentation, rx = Math.PI / 2, ry = 0) => {
    const m = new THREE.Mesh(new THREE.TorusGeometry(r, 0.008, 6, 60), glow(color, 1.2));
    m.rotation.set(rx, ry, 0);
    g.add(m);
  };
  const n = name.toLowerCase();
  if (n.includes("solar")) {
    ball(0.12, "#ffb347", 0, 0, 0, 1.6);
    [["#9fb4ff", 0.22], ["#7fd1ff", 0.32], ["#e0a070", 0.42], ["#f2d49b", 0.54]].forEach(([c, r], i) => {
      ring(r as number, "#ffffff");
      ball(0.03 + i * 0.008, c as string, Math.cos(i * 1.7) * (r as number), 0, Math.sin(i * 1.7) * (r as number));
    });
  } else if (n.includes("atom")) {
    ball(0.07, "#ff7a6b", 0, 0, 0, 1.2);
    for (let i = 0; i < 3; i++) {
      ring(0.24, "#8fd3ff", Math.PI / 2 + i * 1.05, i * 0.6);
      ball(0.025, "#8fd3ff", Math.cos(i * 2.1) * 0.24, Math.sin(i * 2.1) * 0.12, Math.sin(i * 2.1) * 0.2, 1.4);
    }
  } else if (n.includes("water")) {
    ball(0.11, "#ff5a5a");
    ball(0.07, "#f4f4f4", 0.13, -0.08, 0);
    ball(0.07, "#f4f4f4", -0.13, -0.08, 0);
  } else if (n.includes("dna")) {
    for (let i = 0; i < 14; i++) {
      const a = i * 0.55, y = -0.3 + i * 0.045;
      ball(0.022, "#7cb8f2", Math.cos(a) * 0.1, y, Math.sin(a) * 0.1, 1.1);
      ball(0.022, "#f2a65a", -Math.cos(a) * 0.1, y, -Math.sin(a) * 0.1, 1.1);
    }
  } else if (n.includes("heart")) {
    ball(0.13, "#d9434b", -0.05, 0, 0, 0.6);
    ball(0.13, "#d9434b", 0.05, 0, 0, 0.6);
    const tip = new THREE.Mesh(new THREE.ConeGeometry(0.16, 0.22, 20), glow("#d9434b", 0.6));
    tip.rotation.z = Math.PI;
    tip.position.y = -0.14;
    g.add(tip);
  } else if (n.includes("cell")) {
    const wall = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.28, 0.28), new THREE.MeshStandardMaterial({ color: "#6fd3a0", transparent: true, opacity: 0.35, emissive: "#6fd3a0", emissiveIntensity: 0.4 }));
    g.add(wall);
    ball(0.06, "#3f8f5a", 0.08, 0, 0);
    ball(0.035, "#2fd06a", -0.12, 0.05, 0.05, 1.2);
    ball(0.035, "#2fd06a", -0.08, -0.06, -0.06, 1.2);
  } else if (n.includes("circuit")) {
    ring(0.2, "#f2c26b", 0, 0);
    ball(0.05, "#fff2a8", 0, 0.2, 0, 2);
  } else if (n.includes("volcano")) {
    const cone = new THREE.Mesh(new THREE.ConeGeometry(0.28, 0.3, 24, 1, true), new THREE.MeshStandardMaterial({ color: "#5a4636", roughness: 0.9 }));
    g.add(cone);
    ball(0.06, "#ff6a2a", 0, 0.14, 0, 2.2);
  } else ball(0.15, accent, 0, 0, 0, 1);
  return g;
}

/** A stone archway with a softly swirling light, leading to another world. */
function portalArch(color: THREE.Color) {
  const group = new THREE.Group();
  const stone = new THREE.MeshStandardMaterial({ color: "#d9cdb8", roughness: 0.62 });
  const pillar = new THREE.BoxGeometry(0.3, 2.2, 0.34);
  for (const x of [-0.95, 0.95]) {
    const p = new THREE.Mesh(pillar, stone);
    p.position.set(x, 1.1, 0);
    p.castShadow = p.receiveShadow = true;
    group.add(p);
  }
  const arch = new THREE.Mesh(new THREE.TorusGeometry(0.95, 0.16, 12, 36, Math.PI), stone);
  arch.position.y = 2.2;
  arch.castShadow = true;
  group.add(arch);
  const step = new THREE.Mesh(new THREE.BoxGeometry(2.4, 0.12, 0.9), stone);
  step.position.y = 0.06;
  step.receiveShadow = true;
  group.add(step);
  const shape = new THREE.Shape();
  shape.moveTo(-0.8, 0.12);
  shape.lineTo(-0.8, 2.2);
  shape.absarc(0, 2.2, 0.8, Math.PI, 0, true);
  shape.lineTo(0.8, 0.12);
  shape.closePath();
  const material = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    side: THREE.DoubleSide,
    fog: false,
    uniforms: { time: { value: 0 }, tint: { value: color.clone() } },
    vertexShader: "varying vec2 vP; void main(){ vP = position.xy; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }",
    fragmentShader: `uniform float time; uniform vec3 tint; varying vec2 vP;
      void main(){
        vec2 p = (vP - vec2(0.0, 1.45)) / vec2(0.8, 1.35);
        float r = length(p);
        float a = atan(p.y, p.x);
        float swirl = 0.5 + 0.5 * sin(a * 3.0 + r * 9.0 - time * 1.4);
        float glow = smoothstep(1.08, 0.0, r);
        vec3 c = mix(tint * 0.55, vec3(1.0, 0.96, 0.9), pow(glow, 4.0) * 0.55);
        gl_FragColor = vec4(c * (0.55 + 0.6 * swirl), glow * (0.5 + 0.35 * swirl));
      }`,
  });
  group.add(new THREE.Mesh(new THREE.ShapeGeometry(shape, 24), material));
  return { group, material };
}

export async function mountWorld(host: HTMLElement, options: WorldOptions): Promise<WorldHandle> {
  const { config } = options;
  const progress = (f: number, label: string) => options.onProgress?.(f, label);
  progress(0.08, "Setting the scene");
  // Quality steps: 0 full · 1 no shadows, at most 1x · 2 at 0.75x · 3 at 0.5x. Phones, small CPUs and
  // software WebGL start lighter, and slow frames step down during the visit (never back up).
  // `?quality=0..3` pins a step, for reproducible screenshots and measurements.
  const pinnedParam = new URLSearchParams(window.location.search).get("quality");
  const pinnedStep = pinnedParam !== null && /^[0-3]$/.test(pinnedParam) ? Number(pinnedParam) : null;
  const smallDevice = (navigator.hardwareConcurrency ?? 8) <= 4 || /Mobi|Android/i.test(navigator.userAgent);
  const lowEnd = smallDevice || (pinnedStep === null && softwareRenderer());
  const renderer = new THREE.WebGLRenderer({ antialias: pinnedStep === null ? !lowEnd : pinnedStep === 0, powerPreference: "high-performance" });
  // The renderer's own context is the real answer: remember it, and trust it over a stale memory.
  const actualSoftware = isSoftwareContext(renderer.getContext());
  rememberSoftware(actualSoftware);
  const software = pinnedStep === null && actualSoftware;
  const baseRatio = Math.min(window.devicePixelRatio || 1, lowEnd || software ? 1 : 1.25);
  const RATIOS = [baseRatio, Math.min(baseRatio, 1), Math.min(baseRatio, 1) * 0.75, Math.min(baseRatio, 1) * 0.5];
  let qualityStep = pinnedStep ?? (software ? 3 : 0);
  renderer.setPixelRatio(RATIOS[qualityStep]);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.AgXToneMapping;
  renderer.toneMappingExposure = config.exposure;
  renderer.shadowMap.enabled = (pinnedStep === null ? !(lowEnd || software) : pinnedStep === 0) && config.outdoor;
  renderer.shadowMap.type = THREE.PCFShadowMap;
  const canvas = renderer.domElement;
  canvas.style.cssText = "position:absolute;inset:0;width:100%;height:100%;display:block;outline:none";
  canvas.tabIndex = -1;

  const scene = new THREE.Scene();
  scene.fog = new THREE.FogExp2(new THREE.Color(config.fog.color), config.fog.density);
  scene.add(skyDome(config.sky));
  const pmrem = new THREE.PMREMGenerator(renderer);
  const env = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environment = env;
  scene.environmentIntensity = config.outdoor ? 0.35 : 0.5;
  scene.add(new THREE.HemisphereLight(config.sky.top, config.sky.ground, config.outdoor ? 0.55 : 0.5));

  let sunLight: THREE.DirectionalLight | null = null;
  if (config.sun) {
    const sun = (sunLight = new THREE.DirectionalLight(config.sun.color, config.sun.intensity));
    const dir = v3(config.sun.dir).normalize();
    sun.position.copy(dir.clone().multiplyScalar(-60));
    sun.target.position.set(0, 0, 0);
    sun.castShadow = renderer.shadowMap.enabled;
    const span = Math.max(config.bounds.max[0] - config.bounds.min[0], config.bounds.max[1] - config.bounds.min[1]) / 2 + 6;
    Object.assign(sun.shadow.camera, { left: -span, right: span, top: span, bottom: -span, near: 1, far: 160 });
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.bias = -0.0004;
    sun.shadow.normalBias = 0.03;
    scene.add(sun, sun.target);
  }

  if (config.outdoor) {
    const ground = new THREE.Mesh(new THREE.CircleGeometry(300, 48).rotateX(-Math.PI / 2), new THREE.MeshStandardMaterial({ color: config.sky.ground, roughness: 1 }));
    ground.position.y = -0.03;
    ground.receiveShadow = true;
    scene.add(ground);
  }

  const disposables: { dispose: () => void }[] = [env, pmrem];
  const content = new THREE.Group();
  scene.add(content);

  if (config.scene) {
    const data: SceneJson = await (await fetch(config.scene)).json();
    progress(0.4, "Raising the walls");
    const geometries = new Map<string, THREE.BufferGeometry>();
    const materials = data.materials.map((m) => {
      // Pure-black "shadow" boxes read as holes; give them a warm deep tone instead.
      const shade = /shadow/i.test(m.name) ? [0.16, 0.11, 0.08] : m.color;
      const material = new THREE.MeshStandardMaterial({
        color: new THREE.Color().setRGB(shade[0], shade[1], shade[2], THREE.SRGBColorSpace),
        roughness: Math.min(1, Math.max(0.05, m.rough)),
        metalness: m.metal,
        transparent: m.opacity < 1,
        opacity: m.opacity,
        depthWrite: m.opacity >= 1,
      });
      if (m.emissive.some((c) => c > 0.01)) {
        material.emissive.setRGB(m.emissive[0], m.emissive[1], m.emissive[2]);
        material.emissiveIntensity = 1.2;
      }
      disposables.push(material);
      return material;
    });
    const matrix = new THREE.Matrix4();
    const hidden = hiddenParts(data, config.hide);
    for (const group of data.groups) {
      if (!geometries.has(group.mesh)) geometries.set(group.mesh, primitive(group.mesh));
      const kept: number[] = [];
      for (let i = 0; i < group.m.length / 16; i++) if (!hidden(group.m[i * 16 + 12], group.m[i * 16 + 13], group.m[i * 16 + 14])) kept.push(i);
      if (!kept.length) continue;
      const mesh = new THREE.InstancedMesh(geometries.get(group.mesh)!, materials[group.mat], kept.length);
      kept.forEach((src, i) => mesh.setMatrixAt(i, matrix.fromArray(group.m, src * 16)));
      mesh.instanceMatrix.needsUpdate = true;
      mesh.computeBoundingSphere();
      mesh.castShadow = renderer.shadowMap.enabled && !materials[group.mat].transparent;
      mesh.receiveShadow = true;
      content.add(mesh);
    }
    geometries.forEach((g) => disposables.push(g));
    if (!config.outdoor) {
      for (const light of data.lights.filter((l) => l.type === "point" || l.type === "spot").slice(0, 10)) {
        const point = new THREE.PointLight(new THREE.Color(light.color[0], light.color[1], light.color[2]), light.intensity * 2.6, light.range * 1.4, 1.8);
        point.position.copy(v3(light.pos));
        scene.add(point);
      }
    }
  }

  const pieces: SetPiece[] = config.setPieces === "rome" ? romeSetPieces(renderer.shadowMap.enabled) : [];
  for (const p of pieces) {
    content.add(p.object);
    disposables.push(p);
  }

  for (const prop of config.props ?? []) {
    const gltf = await new GLTFLoader().loadAsync(prop.url);
    gltf.scene.position.copy(v3(prop.pos));
    gltf.scene.rotation.y = prop.rotY ?? 0;
    gltf.scene.scale.setScalar(prop.scale ?? 1);
    gltf.scene.traverse((o) => {
      const mesh = o as THREE.Mesh;
      if (mesh.isMesh) {
        mesh.castShadow = renderer.shadowMap.enabled;
        mesh.receiveShadow = true;
      }
    });
    content.add(gltf.scene);
  }
  progress(0.68, "Placing the details");

  // Exhibits without a model in the scene get a stand-in.
  const accent = new THREE.Color(options.accent);
  const hotspots = options.exhibits
    .map((e) => ({ name: e.name, accent: e.accent ?? options.accent, pos: config.hotspots[e.name] ? v3(config.hotspots[e.name]) : null }))
    .filter((h): h is { name: string; accent: string; pos: THREE.Vector3 } => Boolean(h.pos));
  const spinning: THREE.Object3D[] = [];
  const portals: THREE.ShaderMaterial[] = [];
  const centre = v3(config.spawn.pos).setY(0);
  if (config.standins === "holo") {
    for (const h of hotspots) {
      const model = hologram(h.name, accent);
      model.position.copy(h.pos).setY(h.pos.y - 0.35);
      content.add(model);
      spinning.push(model);
    }
  } else if (config.standins === "portal") {
    for (const h of hotspots) {
      const { group, material } = portalArch(new THREE.Color(h.accent));
      group.position.set(h.pos.x, 0, h.pos.z);
      group.lookAt(centre.x, 0, centre.z);
      content.add(group);
      portals.push(material);
    }
  } else if (!config.scene) {
    for (const h of hotspots) {
      const p = plinth(h.name, accent);
      p.position.set(h.pos.x, 0, h.pos.z);
      p.lookAt(centre.x, 0, centre.z);
      content.add(p);
    }
  }

  /* --------------------------------------------------------- the guides -- */
  const placements = options.guides.map((id, i) => {
    const spot = i === 0 ? config.guide : config.guides?.[id];
    const pos = spot ? v3(spot.pos) : v3(config.guide.pos).add(new THREE.Vector3(1.6 * i, 0, 0));
    const face = spot ? v3(spot.faceTo) : v3(config.guide.faceTo);
    return { id, pos, yaw: Math.atan2(face.x - pos.x, face.z - pos.z) };
  });
  const guides: PlacedGuide[] = placements.map((p) => ({ id: p.id, rig: null, home: p.pos, bodyYaw: p.yaw, turning: false }));
  let active = guides.find((g) => g.id === options.active) ?? guides[0];
  let complete = false; // lights and set pieces are all in place
  const loadGuide = async (g: PlacedGuide) => {
    try {
      const rig = rigGuide(await loadModel(guideModel(g.id)));
      rig.root.traverse((o) => ((o as THREE.Mesh).isMesh && (o.castShadow = renderer.shadowMap.enabled)));
      rig.root.add(contactShadow());
      rig.root.position.copy(g.home);
      rig.root.rotation.y = g.bodyYaw;
      // A guide that arrives once the scene is complete has its shaders built off the main
      // thread first, so walking doesn't hitch when it appears.
      if (complete) await renderer.compileAsync(rig.root, camera, scene).catch(() => {});
      g.rig = rig;
      scene.add(rig.root);
    } catch (error) {
      console.warn(`Guide ${g.id} unavailable in world view`, error);
    }
  };
  // Wait for the guide you'll talk to first; the others arrive in the background.
  await Promise.race([loadGuide(active), new Promise((r) => setTimeout(r, 20000))]);
  for (const g of guides) if (g !== active) void loadGuide(g);
  progress(0.92, "Your guide is arriving");

  // A soft key and rim light follow the guide you're talking to.
  const key = new THREE.SpotLight(config.outdoor ? 0xffe6cc : 0xffe2c4, config.outdoor ? 1.1 : 2.2, 0, 0.42, 0.75, 0);
  const rim = new THREE.SpotLight(config.outdoor ? 0xcfe0ff : new THREE.Color(options.accent).lerp(new THREE.Color(0xffffff), 0.5), config.outdoor ? 1.6 : 2.0, 0, 0.4, 0.8, 0);
  scene.add(key, key.target, rim, rim.target);
  const lightGuide = (g: PlacedGuide) => {
    const face = new THREE.Vector3(Math.sin(g.bodyYaw), 0, Math.cos(g.bodyYaw));
    const side = config.talkSide ?? 1;
    key.position.copy(g.home).addScaledVector(face.clone().applyAxisAngle(Y, side * 0.7), 2.6).setY(g.home.y + 2.7);
    rim.position.copy(g.home).addScaledVector(face, -2.2).setY(g.home.y + 2.8);
    key.target.position.copy(g.home).setY(g.home.y + 1.25);
    rim.target.position.copy(g.home).setY(g.home.y + 1.4);
  };
  lightGuide(active);

  /* ------------------------------------------------------------ camera -- */
  const camera = new THREE.PerspectiveCamera(55, 1, 0.1, 900);
  let mode: WorldMode = "talk";
  let view: { kind: "guide" } | { kind: "exhibit"; name: string } = { kind: "guide" };
  const eye = v3(config.talk.pos);
  const look = v3(config.talk.look);
  let fov = 40;
  let yaw = 0;
  let pitch = 0;
  const raycaster = new THREE.Raycaster();
  const setYawPitch = () => {
    const d = look.clone().sub(eye);
    yaw = Math.atan2(-d.x, -d.z);
    pitch = Math.atan2(d.y, Math.hypot(d.x, d.z));
  };
  const forwardOf = (y: number, p: number) => new THREE.Vector3(-Math.sin(y) * Math.cos(p), Math.sin(p), -Math.cos(y) * Math.cos(p));

  /** Aims at `target` from `dist` away so it sits in the part of the screen the interface leaves free. */
  const aim = (from: THREE.Vector3, target: THREE.Vector3, midY: number, f: number) => {
    const w = host.clientWidth || 1;
    const h = host.clientHeight || 1;
    const { ndcX, ndcY } = freeArea(w, h, options.insets());
    const tanV = Math.tan(THREE.MathUtils.degToRad(f / 2));
    const tanH = tanV * (w / h);
    const fwd = target.clone().sub(from).setY(0);
    const dist = fwd.length() || 1;
    fwd.normalize();
    const right = new THREE.Vector3().crossVectors(fwd, Y).normalize();
    const out = target.clone().addScaledVector(right, -ndcX * dist * tanH);
    out.y = midY - ndcY * dist * tanV;
    return out;
  };

  const guideShot = (g: PlacedGuide): Shot => {
    const w = host.clientWidth || 1;
    const h = host.clientHeight || 1;
    const ins = options.insets();
    const portrait = w / h < 0.95;
    const f = portrait ? 50 : 34;
    const tanV = Math.tan(THREE.MathUtils.degToRad(f / 2));
    const { freeW, freeH } = freeArea(w, h, ins);
    const headY = g.home.y + (g.rig?.headHeight ?? 1.6);
    // A medium shot: the top of the head down to mid-thigh fills most of the free
    // part of the screen (about 0.95 m of guide), with a little headroom.
    const span = portrait ? 0.82 : 0.95;
    const fill = portrait ? 0.84 : 0.74;
    let dist = span / fill / freeH / 2 / tanV;
    dist = Math.max(dist, (portrait ? 0.4 : 0.5) / (tanV * (w / h) * freeW));
    dist = THREE.MathUtils.clamp(dist, 1.3, 4.6);
    const face = new THREE.Vector3(Math.sin(g.bodyYaw), 0, Math.cos(g.bodyYaw));
    const dir = face.applyAxisAngle(Y, (config.talkSide ?? 1) * 0.36);
    const head = g.home.clone().setY(headY);
    raycaster.set(head, dir);
    raycaster.far = dist;
    const hit = raycaster.intersectObject(content, true)[0];
    if (hit) dist = Math.max(1.05, hit.distance - 0.3);
    const pos = head.clone().addScaledVector(dir, dist);
    pos.y = THREE.MathUtils.clamp(headY - 0.08, 1.2, 1.75);
    return { pos, look: aim(pos, g.home.clone(), g.home.y + (portrait ? 1.4 : 1.32), f), fov: f };
  };

  const exhibitShot = (name: string): Shot | null => {
    const h = hotspots.find((x) => x.name === name);
    if (!h) return null;
    const fixed = config.views?.[name];
    if (fixed) return { pos: v3(fixed.pos), look: v3(fixed.look), fov: 48 };
    const f = 40;
    const away = eye.clone().sub(h.pos).setY(0);
    if (away.lengthSq() < 0.01) away.set(0, 0, -1);
    const dist = config.outdoor ? 10 : 2.6;
    const pos = h.pos.clone().add(away.normalize().multiplyScalar(dist));
    pos.y = config.outdoor ? Math.max(2.2, h.pos.y * 0.55) : THREE.MathUtils.clamp(h.pos.y + 0.25, 1.4, 1.9);
    return { pos, look: aim(pos, h.pos.clone(), h.pos.y, f), fov: f };
  };

  let tween: { e0: THREE.Vector3; l0: THREE.Vector3; f0: number; e1: THREE.Vector3; l1: THREE.Vector3; f1: number; t: number; dur: number } | null = null;
  const flyTo = (shot: Shot, dur = 1.5) => {
    tween = { e0: eye.clone(), l0: look.clone(), f0: fov, e1: shot.pos.clone(), l1: shot.look.clone(), f1: shot.fov, t: 0, dur: options.reducedMotion() ? 0.001 : dur };
  };

  let shot: Shot = guideShot(active);
  let shotKey = "";
  const currentShot = () => {
    const ins = options.insets();
    const k = `${active.id}|${view.kind === "exhibit" ? view.name : ""}|${host.clientWidth}x${host.clientHeight}|${Math.round(ins.right)}|${Math.round(ins.bottom)}|${Math.round(ins.top ?? 0)}|${active.rig ? 1 : 0}`;
    if (k !== shotKey) {
      shotKey = k;
      shot = (view.kind === "exhibit" ? exhibitShot(view.name) : null) ?? guideShot(active);
    }
    return shot;
  };
  eye.copy(shot.pos);
  look.copy(shot.look);
  fov = shot.fov;

  const frame = () => {
    const w = host.clientWidth || 1;
    const h = host.clientHeight || 1;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
  };
  frame();
  host.appendChild(canvas);

  /* ---------------------------------------------------------- hotspots -- */
  const layer = document.createElement("div");
  layer.style.cssText = "position:absolute;inset:0;pointer-events:none;overflow:hidden";
  host.appendChild(layer);
  const markers = hotspots.map((h) => {
    const el = document.createElement("button");
    el.type = "button";
    el.setAttribute("aria-label", `Ask about ${h.name}`);
    el.dataset.hotspot = h.name;
    el.style.cssText = "position:absolute;left:0;top:0;pointer-events:auto;display:none;align-items:center;gap:8px;min-height:32px;padding:6px 13px 6px 9px;border-radius:999px;" +
      "background:rgba(10,10,16,.66);backdrop-filter:blur(10px);-webkit-backdrop-filter:blur(10px);border:1px solid rgba(255,255,255,.2);color:#f6f1e8;" +
      "font:600 12.5px/1.1 var(--font-inter),system-ui,sans-serif;white-space:nowrap;cursor:pointer;transition:background .2s,border-color .2s,box-shadow .2s;will-change:transform";
    el.innerHTML = `<span style="position:relative;width:10px;height:10px;border-radius:50%;background:${h.accent};box-shadow:0 0 12px ${h.accent}"><span class="animate-ping" style="position:absolute;inset:0;border-radius:50%;background:${h.accent};opacity:.6"></span></span>`;
    el.append(h.name);
    el.addEventListener("click", (e) => {
      e.stopPropagation();
      options.onHotspot(h.name);
    });
    layer.appendChild(el);
    return { ...h, el };
  });
  let gazed: string | null = null;
  const projected = new THREE.Vector3();
  const labelSize = new Map<HTMLElement, { w: number; h: number }>();
  const placed: { l: number; t: number; r: number; b: number }[] = [];
  const updateMarkers = () => {
    let best: { name: string; score: number } | null = null;
    const w = host.clientWidth;
    const h = host.clientHeight;
    const slots: { m: (typeof markers)[number]; x: number; y: number; s: number; distance: number }[] = [];
    for (const m of markers) {
      projected.copy(m.pos).project(camera);
      const distance = m.pos.distanceTo(eye);
      const show = mode === "explore" && projected.z < 1 && Math.abs(projected.x) < 1.1 && Math.abs(projected.y) < 1.1 && distance < 70;
      if (!show) {
        m.el.style.display = "none";
        continue;
      }
      const near = config.outdoor ? 32 : 8;
      if (distance < near && Math.abs(projected.x) < 0.28 && Math.abs(projected.y) < 0.4) {
        const score = Math.hypot(projected.x, projected.y * 0.7) + distance / (near * 4);
        if (!best || score < best.score) best = { name: m.name, score };
      }
      const s = THREE.MathUtils.clamp(9 / distance, 0.8, 1.1) * (gazed === m.name ? 1.1 : 1);
      slots.push({ m, x: (projected.x * 0.5 + 0.5) * w, y: (-projected.y * 0.5 + 0.5) * h, s, distance });
    }
    // Labels never overlap one another or the header. The gazed label, then the nearest, keep
    // their place; another steps down or up by a label's height, and one with no free spot
    // nearby waits, hidden, until the view changes.
    slots.sort((a, b) => (a.m.name === gazed ? -1 : b.m.name === gazed ? 1 : a.distance - b.distance));
    placed.length = 0;
    const top = (options.insets().top ?? 0) + 8;
    for (const { m, x, y, s, distance } of slots) {
      if (m.el.style.display === "none") m.el.style.display = "inline-flex";
      let size = labelSize.get(m.el);
      if (!size) {
        size = { w: m.el.offsetWidth, h: m.el.offsetHeight };
        if (size.w > 0) labelSize.set(m.el, size);
      }
      const rawW = size.w || 140;
      const bw = rawW * s;
      const bh = (size.h || 32) * s;
      const left = x - 12 + (rawW - bw) / 2; // scale() works about the label's centre
      const step = bh + 6;
      let spot: number | null = null;
      for (const dy of [0, step, -step, 2 * step, -2 * step]) {
        const box = { l: left, t: y + dy - bh / 2, r: left + bw, b: y + dy + bh / 2 };
        if (box.t < top || box.b > h) continue;
        if (placed.some((p) => box.l < p.r + 4 && box.r > p.l - 4 && box.t < p.b + 4 && box.b > p.t - 4)) continue;
        placed.push(box);
        spot = y + dy;
        break;
      }
      if (spot === null) {
        m.el.style.display = "none";
        continue;
      }
      m.el.style.transform = `translate(${x}px, ${spot}px) translate(-12px, -50%) scale(${s})`;
      m.el.style.zIndex = String(1000 - Math.round(distance));
      m.el.style.borderColor = gazed === m.name ? m.accent : "rgba(255,255,255,.2)";
      m.el.style.boxShadow = gazed === m.name ? `0 0 0 3px ${m.accent}44` : "none";
    }
    const next = mode === "explore" ? (best?.name ?? null) : null;
    if (next !== gazed) {
      gazed = next;
      options.onGaze?.(gazed);
    }
  };

  /* ---------------------------------------------------------- controls -- */
  const keys = new Set<string>();
  const target = { pos: null as THREE.Vector3 | null };
  const drag = { active: false, x: 0, y: 0, moved: 0, id: -1 };
  const floor = new THREE.Plane(new THREE.Vector3(0, 1, 0), 0);
  const clampToBounds = (p: THREE.Vector3) => {
    p.x = THREE.MathUtils.clamp(p.x, config.bounds.min[0], config.bounds.max[0]);
    p.z = THREE.MathUtils.clamp(p.z, config.bounds.min[1], config.bounds.max[1]);
    return p;
  };
  const onDown = (e: PointerEvent) => {
    if (mode !== "explore") return;
    drag.active = true;
    drag.x = e.clientX;
    drag.y = e.clientY;
    drag.moved = 0;
    drag.id = e.pointerId;
    canvas.setPointerCapture(e.pointerId);
    canvas.style.cursor = "grabbing";
  };
  const onMove = (e: PointerEvent) => {
    if (!drag.active || e.pointerId !== drag.id) return;
    const dx = e.clientX - drag.x;
    const dy = e.clientY - drag.y;
    drag.x = e.clientX;
    drag.y = e.clientY;
    drag.moved += Math.abs(dx) + Math.abs(dy);
    const speed = e.pointerType === "touch" ? 0.006 : 0.0042;
    yaw += dx * speed;
    pitch = THREE.MathUtils.clamp(pitch + dy * speed, -1.2, 1.2);
    tween = null;
  };
  const onUp = (e: PointerEvent) => {
    if (!drag.active || e.pointerId !== drag.id) return;
    drag.active = false;
    canvas.style.cursor = "grab";
    if (drag.moved > 6) return;
    // A tap walks to that spot.
    const r = canvas.getBoundingClientRect();
    raycaster.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), camera);
    raycaster.far = Infinity;
    const hit = raycaster.ray.intersectPlane(floor, new THREE.Vector3());
    if (hit && hit.distanceTo(eye) < 60) {
      target.pos = clampToBounds(hit.setY(1.65));
      tween = null;
    }
  };
  // Keys belong to a text field or an open sheet (sheets trap focus), not to walking.
  const typing = () => {
    const el = document.activeElement as HTMLElement | null;
    return !!el && (el.tagName === "INPUT" || el.tagName === "TEXTAREA" || el.tagName === "SELECT" || el.isContentEditable || !!el.closest('[role="dialog"]'));
  };
  // E is reserved for "ask about what I'm looking at", so turning is on the arrow keys only.
  const MOVE_KEYS = ["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright", "shift"];
  const onKey = (e: KeyboardEvent) => {
    if (mode !== "explore" || typing() || e.ctrlKey || e.metaKey || e.altKey) return;
    const k = e.key.toLowerCase();
    if (k === "e" && e.type === "keydown" && gazed && !e.repeat) {
      options.onHotspot(gazed);
      return;
    }
    if (MOVE_KEYS.includes(k)) {
      if (e.type === "keydown") {
        keys.add(k);
        target.pos = null;
        tween = null;
        if (k.startsWith("arrow")) e.preventDefault();
      } else keys.delete(k);
    }
  };
  const onKeyUp = (e: KeyboardEvent) => keys.delete(e.key.toLowerCase());
  const onBlur = () => keys.clear();
  const onWheel = (e: WheelEvent) => {
    if (mode !== "explore") return;
    e.preventDefault();
    target.pos = clampToBounds(eye.clone().addScaledVector(forwardOf(yaw, 0), -Math.sign(e.deltaY) * 2.5).setY(1.65));
  };
  canvas.addEventListener("pointerdown", onDown);
  canvas.addEventListener("pointermove", onMove);
  canvas.addEventListener("pointerup", onUp);
  canvas.addEventListener("pointercancel", onUp);
  canvas.addEventListener("wheel", onWheel, { passive: false });
  window.addEventListener("keydown", onKey);
  window.addEventListener("keyup", onKeyUp);
  window.addEventListener("blur", onBlur);

  const showExhibit = (name: string) => {
    if (mode === "talk") {
      view = { kind: "exhibit", name };
      const s = exhibitShot(name);
      if (s) flyTo(s, 1.7);
      return;
    }
    const h = hotspots.find((x) => x.name === name);
    if (!h) return;
    // A walking visitor always lands somewhere they can stand, never inside a wall.
    const fixed = config.views?.[name];
    if (fixed) {
      target.pos = null;
      const pos = v3(fixed.walk ?? fixed.pos);
      collideRings(pos);
      flyTo({ pos, look: v3(fixed.look), fov: 55 }, 1.8);
      return;
    }
    const away = eye.clone().sub(h.pos).setY(0);
    if (away.lengthSq() < 0.01) away.set(0, 0, 1);
    const pos = clampToBounds(h.pos.clone().add(away.normalize().multiplyScalar(config.outdoor ? 9 : 2.6)).setY(config.outdoor ? 2.2 : 1.6));
    collideRings(pos);
    target.pos = null;
    flyTo({ pos, look: h.pos.clone(), fov: 55 }, 1.6);
  };

  /* -------------------------------------------------------------- loop -- */
  let visible = true;
  const io = new IntersectionObserver(([entry]) => (visible = entry.isIntersecting));
  io.observe(host);
  const ro = new ResizeObserver(frame);
  ro.observe(host);
  let last = performance.now();
  let t = 0;
  let raf = 0;
  let cost = 0;
  let skip = false;
  const tmp = new THREE.Vector3();
  const drift = new THREE.Vector3();
  /** A fixed camera for QA screenshots and stills (`?qa` in the URL). */
  let pinned: Shot | null = null;
  const groundAt = (x: number, z: number) => {
    for (const f of config.floors ?? []) if ((x / f.a) ** 2 + (z / f.b) ** 2 < 1) return f.y;
    return 0;
  };
  // Rings can touch (seating inside the outer wall), so once the first wall decides the push
  // (in or out), keep pushing that way until clear; otherwise the visitor jitters between them.
  const collideRings = (p: THREE.Vector3) => {
    let dir = 0;
    for (let pass = 0; pass < 4; pass++) {
      let hit = false;
      for (const ring of config.rings ?? []) {
        const e = Math.hypot(p.x / ring.a, p.z / ring.b);
        if (e <= ring.inner || e >= ring.outer) continue;
        const deg = ((Math.atan2(p.z / ring.b, p.x / ring.a) * 180) / Math.PI + 360) % 360;
        if (ring.gap && deg > ring.gap[0] && deg < ring.gap[1]) continue;
        if (!dir) dir = e - ring.inner < ring.outer - e ? -1 : 1;
        const s = (dir < 0 ? ring.inner - 0.004 : ring.outer + 0.004) / (e || 1);
        p.x *= s;
        p.z *= s;
        hit = true;
      }
      if (!hit) return;
    }
  };

  const animateGuides = (dt: number) => {
    const reduced = options.reducedMotion();
    for (const g of guides) {
      if (!g.rig) continue;
      const toCam = Math.atan2(eye.x - g.home.x, eye.z - g.home.z);
      const near = eye.distanceTo(g.home) < 14;
      // Turn to face the visitor when they walk around, with a dead zone so it isn't twitchy.
      if (near && mode === "explore") {
        const diff = wrap(toCam - g.bodyYaw);
        if (Math.abs(diff) > 0.85) g.turning = true;
        if (g.turning) {
          g.bodyYaw = wrap(g.bodyYaw + THREE.MathUtils.clamp(diff, -1.5 * dt, 1.5 * dt));
          if (Math.abs(diff) < 0.2) g.turning = false;
        }
        g.rig.root.rotation.y = g.bodyYaw;
      }
      const mine = g === active;
      g.rig.update(dt, {
        level: mine ? options.level() : 0,
        listening: mine && options.listening(),
        thinking: mine && options.thinking(),
        gaze: near ? camera.position : null,
        motion: reduced ? 0.3 : 1,
      });
    }
  };

  // Steps quality down when frames stay slower than ~18 per second for a few seconds.
  let interval = 1 / 30;
  let slowFor = 0;
  const governor = (real: number) => {
    if (pinnedStep !== null || qualityStep >= 3 || t < 4 || real > 2) return;
    interval += (real - interval) * 0.15;
    slowFor = interval > 0.055 ? slowFor + real : 0;
    if (slowFor < 2.5) return;
    qualityStep += 1;
    slowFor = 0;
    interval = 1 / 30;
    renderer.setPixelRatio(RATIOS[qualityStep]);
    if (renderer.shadowMap.enabled) {
      renderer.shadowMap.enabled = false;
      if (sunLight) sunLight.castShadow = false;
    }
  };

  // Walking moves in short steps, so walls stay solid and speed holds at any frame rate.
  const STEP = 0.05;
  const walk = (h: number, solid: [number, number, number][]) => {
    const forward = forwardOf(yaw, 0);
    const right = new THREE.Vector3(-forward.z, 0, forward.x);
    const move = new THREE.Vector3();
    if (keys.has("w") || keys.has("arrowup")) move.add(forward);
    if (keys.has("s") || keys.has("arrowdown")) move.sub(forward);
    if (keys.has("d")) move.add(right);
    if (keys.has("a")) move.sub(right);
    if (keys.has("arrowleft")) yaw += h * 1.6;
    if (keys.has("arrowright")) yaw -= h * 1.6;
    const speed = (keys.has("shift") ? 9 : 4.2) * (config.outdoor ? 1 : 0.55);
    if (move.lengthSq() > 0) eye.addScaledVector(move.normalize(), speed * h);
    else if (target.pos) {
      tmp.copy(target.pos).sub(eye);
      tmp.y = 0;
      const d = tmp.length();
      if (d < 0.08) target.pos = null;
      else eye.addScaledVector(tmp.normalize(), Math.min(d, Math.max(1.2, d * 2.2) * h * (config.outdoor ? 1.4 : 0.8)));
    }
    collideRings(eye);
    eye.y += ((config.outdoor ? 1.65 : 1.6) + groundAt(eye.x, eye.z) - eye.y) * Math.min(1, h * 3);
    for (const [x, z, r] of solid) {
      tmp.set(eye.x - x, 0, eye.z - z);
      const l = tmp.length();
      if (l < r) eye.set(x + (tmp.x / (l || 1)) * r, eye.y, z + (tmp.z / (l || 1)) * r);
    }
    clampToBounds(eye);
  };

  const tick = () => {
    raf = requestAnimationFrame(tick);
    skip = cost > 20 ? !skip : false;
    if (skip) return;
    const now = performance.now();
    const real = (now - last) / 1000;
    const dt = Math.min(real, 0.25);
    last = now;
    if (!visible || document.hidden) return;
    governor(real);
    t += dt;
    const reduced = options.reducedMotion();

    if (pinned) {
      eye.copy(pinned.pos);
      look.copy(pinned.look);
      fov = pinned.fov;
    } else if (tween) {
      tween.t = Math.min(1, tween.t + dt / tween.dur);
      const k = ease(tween.t);
      eye.lerpVectors(tween.e0, tween.e1, k);
      look.lerpVectors(tween.l0, tween.l1, k);
      fov = tween.f0 + (tween.f1 - tween.f0) * k;
      if (tween.t >= 1) {
        tween = null;
        if (mode === "explore") setYawPitch();
      }
    } else if (mode === "talk") {
      // Follow the framing as the window or panels change size.
      const s = currentShot();
      const k = Math.min(1, dt * 2.2);
      eye.lerp(s.pos, k);
      look.lerp(s.look, k);
      fov += (s.fov - fov) * k;
    } else {
      const solid: [number, number, number][] = [...(config.blockers ?? []), ...guides.filter((g) => g.rig).map((g) => [g.home.x, g.home.z, 0.55] as [number, number, number])];
      for (let left = dt; left > 1e-6; left -= STEP) walk(Math.min(STEP, left), solid);
      fov += ((host.clientWidth / (host.clientHeight || 1) < 1 ? 68 : 55) - fov) * Math.min(1, dt * 3);
      look.copy(eye).add(forwardOf(yaw, pitch));
    }

    for (const s of spinning) s.rotation.y += dt * (reduced ? 0.1 : 0.5);
    for (const p of pieces) p.update?.(t, dt, reduced);
    for (const p of portals) p.uniforms.time.value = reduced ? 0 : t;
    drift.set(0, 0, 0);
    if (mode === "talk" && !tween && !reduced) drift.set(Math.sin(t * 0.31) * 0.035, Math.sin(t * 0.23) * 0.02, Math.cos(t * 0.27) * 0.03);
    camera.position.copy(eye).add(drift);
    camera.lookAt(look);
    if (Math.abs(camera.fov - fov) > 0.01) {
      camera.fov = fov;
      camera.updateProjectionMatrix();
    }

    animateGuides(dt);
    renderer.render(scene, camera);
    updateMarkers();
    cost += (performance.now() - now - cost) * 0.1;
  };
  animateGuides(0.016);
  camera.position.copy(eye);
  camera.lookAt(look);
  camera.fov = fov;
  camera.updateProjectionMatrix();
  // Build every shader before the first frame without holding the page: where the browser has
  // KHR_parallel_shader_compile the driver compiles them on its own threads, instead of the first
  // render stalling on each program in turn (about 0.1 s apiece on a D3D11 laptop).
  progress(0.97, "Lighting the scene");
  complete = true;
  await renderer.compileAsync(scene, camera).catch(() => {});
  renderer.render(scene, camera);
  progress(1, "Ready");
  options.onReady();
  tick();

  const setMode = (next: WorldMode) => {
    pinned = null;
    if (next === mode) return;
    mode = next;
    keys.clear();
    target.pos = null;
    canvas.style.cursor = mode === "explore" ? "grab" : "";
    canvas.style.touchAction = mode === "explore" ? "none" : "";
    if (mode === "explore") {
      setYawPitch();
      flyTo({ pos: v3(config.spawn.pos), look: v3(config.spawn.look), fov: host.clientWidth / (host.clientHeight || 1) < 1 ? 68 : 55 }, 1.6);
    } else {
      view = { kind: "guide" };
      shotKey = "";
      flyTo(currentShot(), 1.4);
    }
  };

  return {
    setMode,
    setActive: (id) => {
      const next = guides.find((g) => g.id === id);
      if (!next || next === active) return;
      active = next;
      lightGuide(active);
      view = { kind: "guide" };
      shotKey = "";
      if (mode === "talk") flyTo(currentShot(), 1.8);
    },
    showExhibit,
    peek: (pos, at, f = 50) => {
      pinned = { pos: v3(pos), look: v3(at), fov: f };
    },
    release: () => {
      pinned = null;
    },
    where: () => ({ eye: eye.toArray(), yaw, camera: camera.position.toArray(), quality: qualityStep, software }),
    showGuide: () => {
      if (mode !== "talk" || view.kind === "guide") return;
      view = { kind: "guide" };
      shotKey = "";
      flyTo(currentShot(), 1.4);
    },
    capture: () => {
      try {
        renderer.render(scene, camera);
        return canvas.toDataURL("image/jpeg", 0.92);
      } catch {
        return null;
      }
    },
    stats: () => ({
      calls: renderer.info.render.calls,
      triangles: renderer.info.render.triangles,
      geometries: renderer.info.memory.geometries,
      textures: renderer.info.memory.textures,
    }),
    dispose: () => {
      cancelAnimationFrame(raf);
      io.disconnect();
      ro.disconnect();
      canvas.removeEventListener("pointerdown", onDown);
      canvas.removeEventListener("pointermove", onMove);
      canvas.removeEventListener("pointerup", onUp);
      canvas.removeEventListener("pointercancel", onUp);
      canvas.removeEventListener("wheel", onWheel);
      window.removeEventListener("keydown", onKey);
      window.removeEventListener("keyup", onKeyUp);
      window.removeEventListener("blur", onBlur);
      scene.traverse((o) => {
        const mesh = o as THREE.Mesh;
        if (mesh.isMesh) {
          mesh.geometry?.dispose();
          (Array.isArray(mesh.material) ? mesh.material : [mesh.material]).forEach((m) => {
            (m as THREE.MeshBasicMaterial | undefined)?.map?.dispose();
            m?.dispose();
          });
        }
      });
      disposables.forEach((d) => d.dispose());
      renderer.dispose();
      renderer.forceContextLoss();
      canvas.remove();
      layer.remove();
    },
  };
}
