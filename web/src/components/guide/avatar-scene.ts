import * as THREE from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js";
import { clone as cloneSkinned } from "three/examples/jsm/utils/SkeletonUtils.js";
import { isSoftwareContext, rememberSoftware } from "@/lib/gpu";

export type Framing = "bust" | "half";

export interface AvatarOptions {
  url: string;
  framing: Framing;
  /** 0–1 loudness of the guide's voice right now. */
  level: () => number;
  listening: () => boolean;
  /** Small turn of the body so the guide stands at a natural three-quarter angle. */
  yaw?: number;
  onReady: () => void;
}

const cache = new Map<string, Promise<THREE.Object3D>>();
export function loadModel(url: string) {
  if (!cache.has(url)) {
    const p = new GLTFLoader().loadAsync(url).then((g) => g.scene);
    p.catch(() => cache.delete(url));
    cache.set(url, p);
  }
  return cache.get(url)!.then((scene) => shareSkeletons(cloneSkinned(scene)));
}

/** GLTFLoader (and SkeletonUtils.clone) give every skinned primitive its own Skeleton, even when
 *  the file has a single skin, and each one recomputes and re-uploads its bone texture every
 *  frame. A guide in a tunic, skirt and sash is nine primitives on one rig, so its parts are
 *  bound back to one shared skeleton when they use the same bones and bind pose. */
export function shareSkeletons(root: THREE.Object3D) {
  const rigs: THREE.Skeleton[] = [];
  root.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    const same = rigs.find((s) => sameRig(s, mesh.skeleton));
    if (!same) rigs.push(mesh.skeleton);
    else if (same !== mesh.skeleton) {
      mesh.skeleton.dispose();
      mesh.bind(same, mesh.bindMatrix);
    }
  });
  return root;
}

function sameRig(a: THREE.Skeleton, b: THREE.Skeleton) {
  if (a === b) return true;
  if (a.bones.length !== b.bones.length) return false;
  for (let i = 0; i < a.bones.length; i++) {
    if (a.bones[i] !== b.bones[i]) return false;
    const x = a.boneInverses[i].elements;
    const y = b.boneInverses[i].elements;
    for (let k = 0; k < 16; k++) if (Math.abs(x[k] - y[k]) > 1e-5) return false;
  }
  return true;
}

/** Starts downloading a guide so it appears instantly later. */
export function preloadAvatar(url: string) {
  void loadModel(url).catch(() => {});
}

const X = new THREE.Vector3(1, 0, 0);
const Y = new THREE.Vector3(0, 1, 0);
const Z = new THREE.Vector3(0, 0, 1);
const tmpQ = new THREE.Quaternion();
const parentQ = new THREE.Quaternion();
const tmpV = new THREE.Vector3();

/** Rotates a bone about a world-space axis through its own pivot. */
function rotateWorld(bone: THREE.Object3D, axis: THREE.Vector3, angle: number) {
  if (!angle || !bone.parent) return;
  bone.parent.getWorldQuaternion(parentQ);
  tmpQ.setFromAxisAngle(axis, angle);
  const delta = parentQ.clone().invert().multiply(tmpQ).multiply(parentQ);
  bone.quaternion.premultiply(delta);
  bone.updateMatrixWorld(true);
}

/** Moves a bone along a world-space vector. */
function translateWorld(bone: THREE.Object3D, offset: THREE.Vector3) {
  if (!bone.parent) return;
  const world = bone.getWorldPosition(new THREE.Vector3()).add(offset);
  bone.position.copy(bone.parent.worldToLocal(world));
  bone.updateMatrixWorld(true);
}

const worldY = (o: THREE.Object3D) => o.getWorldPosition(tmpV).y;
const worldZ = (o: THREE.Object3D) => o.getWorldPosition(tmpV).z;

/** Picks the rotation sign that moves `probe` in the wanted direction. */
function signFor(bone: THREE.Object3D, axis: THREE.Vector3, probe: THREE.Object3D, measure: (o: THREE.Object3D) => number, want: 1 | -1) {
  const saved = bone.quaternion.clone();
  const before = measure(probe);
  rotateWorld(bone, axis, 0.2);
  const after = measure(probe);
  bone.quaternion.copy(saved);
  bone.updateMatrixWorld(true);
  return Math.sign(after - before) === want ? 1 : -1;
}

/** Hair cards, lashes and texture tweaks shared by every view of a guide. */
export function prepareMaterials(model: THREE.Object3D) {
  model.traverse((o) => {
    const mesh = o as THREE.Mesh;
    if (!mesh.isMesh) return;
    mesh.frustumCulled = false;
    const materials = Array.isArray(mesh.material) ? mesh.material : [mesh.material];
    for (const m of materials as THREE.MeshPhysicalMaterial[]) {
      m.vertexColors = false; // some source models carry unused paint channels
      if (m.map) m.map.anisotropy = 8;
      m.envMapIntensity = 0.8;
      if (/opacity|glasses/.test(m.name)) {
        // Hair cards and lashes: cut out instead of sorting transparent layers,
        // with soft edges where the canvas has MSAA. The source cards are glossy
        // (roughness 0.5, specular 0.7), which catches the sky as white streaks
        // on flat cards, so they are made matte.
        m.transparent = false;
        m.alphaTest = 0.42;
        m.alphaToCoverage = true;
        m.depthWrite = true;
        m.side = THREE.DoubleSide;
        m.roughness = Math.max(m.roughness ?? 0.5, 0.82);
        if ("specularIntensity" in m) m.specularIntensity = 0.25;
        m.envMapIntensity = 0.3;
      }
    }
  });
}

export interface RigInput {
  /** Live voice loudness, 0–1. */
  level: number;
  listening: boolean;
  thinking: boolean;
  /** World-space point the guide should look at (usually the camera). */
  gaze: THREE.Vector3 | null;
  /** 1 = full idle motion, lower values calm the guide (reduced motion). */
  motion: number;
}

export interface GuideRig {
  /** Feet at the origin, facing +Z. Position and turn this, not the model. */
  root: THREE.Group;
  /** Head bone height above the feet, in metres. */
  headHeight: number;
  update: (dt: number, input: RigInput) => void;
}

/**
 * Normalises a guide to 1.75 m, relaxes the bind pose, and returns a rig that
 * animates breathing, gaze, lip sync, gestures, listening and blinking. Used
 * by the portal close-up and by guides standing inside the 3D worlds.
 */
export function rigGuide(model: THREE.Object3D): GuideRig {
  prepareMaterials(model);
  model.updateMatrixWorld(true);
  const box = new THREE.Box3().setFromObject(model);
  model.scale.multiplyScalar(1.75 / (box.max.y - box.min.y || 1));
  model.updateMatrixWorld(true);
  box.setFromObject(model);
  model.position.set(-(box.min.x + box.max.x) / 2, -box.min.y, -(box.min.z + box.max.z) / 2);
  const root = new THREE.Group();
  root.add(model);
  root.updateMatrixWorld(true);

  const find = (name: string) => model.getObjectByName(name.replace(/ /g, "_")) ?? model.getObjectByName(name) ?? null;
  const bone = {
    spine: find("Bip01 Spine"), spine1: find("Bip01 Spine1"), spine2: find("Bip01 Spine2"),
    neck: find("Bip01 Neck"), head: find("Bip01 Head"), jaw: find("Bip01 MJaw"),
    lUpper: find("Bip01 L UpperArm"), rUpper: find("Bip01 R UpperArm"),
    lFore: find("Bip01 L Forearm"), rFore: find("Bip01 R Forearm"),
    lHand: find("Bip01 L Hand"), rHand: find("Bip01 R Hand"),
    lClav: find("Bip01 L Clavicle"), rClav: find("Bip01 R Clavicle"),
    lTop: find("Bip01 LEyeBlinkTop"), rTop: find("Bip01 REyeBlinkTop"),
    lBottom: find("Bip01 LEyeBlinkBottom"), rBottom: find("Bip01 REyeBlinkBottom"),
    lip: find("Bip01 MBottomLip"),
  };

  // Relaxed pose from the bind pose: arms down by the sides, elbows soft.
  for (const [upper, hand] of [[bone.lUpper, bone.lHand], [bone.rUpper, bone.rHand]] as const) {
    if (upper && hand) rotateWorld(upper, Z, signFor(upper, Z, hand, worldY, -1) * THREE.MathUtils.degToRad(40));
  }
  const bendSign = { l: 1, r: 1 };
  if (bone.lFore && bone.lHand) {
    bendSign.l = signFor(bone.lFore, X, bone.lHand, worldZ, 1);
    rotateWorld(bone.lFore, X, bendSign.l * 0.22);
  }
  if (bone.rFore && bone.rHand) {
    bendSign.r = signFor(bone.rFore, X, bone.rHand, worldZ, 1);
    rotateWorld(bone.rFore, X, bendSign.r * 0.22);
  }
  // Positive nod = chin forward and down; positive jaw = mouth opens.
  const jawSign = bone.jaw && bone.lip ? signFor(bone.jaw, X, bone.lip, worldY, -1) : 1;
  const nodSign = bone.head && bone.jaw ? signFor(bone.head, X, bone.jaw, worldZ, 1) : 1;

  const animated = Object.values(bone).filter(Boolean) as THREE.Object3D[];
  const base = new Map(animated.map((b) => [b, { q: b.quaternion.clone(), p: b.position.clone() }]));
  const lidGap = bone.lTop && bone.lBottom ? Math.max(0.004, worldY(bone.lTop) - worldY(bone.lBottom)) : 0.008;
  const headLocal = bone.head ? bone.head.getWorldPosition(new THREE.Vector3()) : new THREE.Vector3(0, 1.6, 0);

  let t = Math.random() * 10;
  let level = 0;
  let energy = 0;
  let listen = 0;
  let think = 0;
  let yaw = 0;
  let pitch = 0;
  let nextBlink = 1.5;
  let blink = 0;
  const axisX = new THREE.Vector3();
  const axisZ = new THREE.Vector3();
  const rootQ = new THREE.Quaternion();
  const local = new THREE.Vector3();

  const update = (dt: number, input: RigInput) => {
    t += dt;
    const raw = Math.min(1, input.level);
    level += (raw - level) * Math.min(1, dt * (raw > level ? 28 : 14));
    energy += ((raw > 0.04 ? 1 : 0) - energy) * Math.min(1, dt * (raw > 0.04 ? 4 : 1.2));
    listen += ((input.listening ? 1 : 0) - listen) * Math.min(1, dt * 3);
    think += ((input.thinking ? 1 : 0) - think) * Math.min(1, dt * 2.5);

    for (const [b, s] of base) {
      b.quaternion.copy(s.q);
      b.position.copy(s.p);
    }
    root.updateMatrixWorld(true);
    root.getWorldQuaternion(rootQ);
    axisX.copy(X).applyQuaternion(rootQ);
    axisZ.copy(Z).applyQuaternion(rootQ);
    const m = input.motion;

    // Where to look: the visitor, glancing up and aside while thinking.
    let yawTarget = 0;
    let pitchTarget = 0;
    if (input.gaze) {
      local.copy(input.gaze);
      root.worldToLocal(local).sub(headLocal);
      yawTarget = THREE.MathUtils.clamp(Math.atan2(local.x, local.z), -1.05, 1.05);
      pitchTarget = THREE.MathUtils.clamp(Math.atan2(local.y, Math.hypot(local.x, local.z)), -0.35, 0.3);
    }
    yawTarget += think * 0.32;
    pitchTarget += think * 0.12;
    yaw += (yawTarget - yaw) * Math.min(1, dt * 3.2);
    pitch += (pitchTarget - pitch) * Math.min(1, dt * 3.2);

    // Breathing and weight shift; leaning in slightly while listening.
    if (bone.spine1) rotateWorld(bone.spine1, axisX, Math.sin(t * 1.5) * 0.012 * m + listen * 0.04);
    if (bone.spine) rotateWorld(bone.spine, axisZ, Math.sin(t * 0.37) * 0.014 * m);
    if (bone.spine2) rotateWorld(bone.spine2, Y, yaw * 0.18);
    if (bone.lClav) rotateWorld(bone.lClav, axisZ, Math.sin(t * 1.5) * 0.008 * m);
    if (bone.rClav) rotateWorld(bone.rClav, axisZ, -Math.sin(t * 1.5) * 0.008 * m);

    // Head: gaze, idle drift, listening tilt, talking nods.
    if (bone.neck) rotateWorld(bone.neck, Y, yaw * 0.35 + Math.sin(t * 0.31) * 0.04 * m);
    if (bone.head) {
      rotateWorld(bone.head, Y, yaw * 0.45 + Math.sin(t * 0.53 + 1) * 0.025 * m);
      rotateWorld(bone.head, axisX, nodSign * (-pitch + Math.sin(t * 0.45) * 0.02 * m + listen * 0.05 + energy * Math.sin(t * 4.6) * 0.035 * m));
      rotateWorld(bone.head, axisZ, listen * 0.07 + Math.sin(t * 0.29) * 0.015 * m);
    }

    // Lip sync from the live voice level; the jaw closes as soon as the audio stops.
    if (bone.jaw) rotateWorld(bone.jaw, axisX, jawSign * Math.min(0.3, level * 0.34));

    // Hands come alive while speaking; one hand rises to the chin while thinking.
    if (energy > 0.01) {
      const e = energy * m;
      if (bone.lUpper) rotateWorld(bone.lUpper, axisX, -bendSign.l * (0.1 + Math.sin(t * 1.3) * 0.06) * e);
      if (bone.rUpper) rotateWorld(bone.rUpper, axisX, -bendSign.r * (0.1 + Math.sin(t * 1.1 + 2) * 0.06) * e);
      if (bone.lFore) rotateWorld(bone.lFore, axisX, bendSign.l * (0.35 + Math.sin(t * 2.1) * 0.18) * e);
      if (bone.rFore) rotateWorld(bone.rFore, axisX, bendSign.r * (0.3 + Math.sin(t * 1.8 + 1) * 0.18) * e);
    }
    if (think > 0.01) {
      if (bone.rUpper) rotateWorld(bone.rUpper, axisX, -bendSign.r * 0.22 * think);
      if (bone.rFore) rotateWorld(bone.rFore, axisX, bendSign.r * 0.95 * think);
    }

    // Blinks, a little slower while thinking.
    nextBlink -= dt;
    if (nextBlink <= 0) {
      blink = 0.16;
      nextBlink = 2.2 + Math.random() * 3.5 + think * 1.5;
    }
    if (blink > 0) {
      blink -= dt;
      const closed = Math.sin(Math.max(0, blink / 0.16) * Math.PI);
      const down = new THREE.Vector3(0, -lidGap * 0.62 * closed, 0);
      const up = new THREE.Vector3(0, lidGap * 0.38 * closed, 0);
      if (bone.lTop) translateWorld(bone.lTop, down);
      if (bone.rTop) translateWorld(bone.rTop, down);
      if (bone.lBottom) translateWorld(bone.lBottom, up);
      if (bone.rBottom) translateWorld(bone.rBottom, up);
    }
  };

  return { root, headHeight: headLocal.y, update };
}

/**
 * A studio close-up of one guide on a transparent canvas (portal and fallback view).
 * Without a GPU (software WebGL) it draws nothing and leaves the studio portrait in place: there a
 * live close-up costs seconds of main-thread time and competes with the world for the CPU.
 */
export async function mountAvatar(host: HTMLElement, options: AvatarOptions): Promise<() => void> {
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, powerPreference: "high-performance" });
  const software = isSoftwareContext(renderer.getContext());
  rememberSoftware(software);
  if (software) {
    renderer.dispose();
    renderer.forceContextLoss();
    return () => {};
  }
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.AgXToneMapping;
  renderer.toneMappingExposure = 1.0;
  renderer.setClearColor(0x000000, 0);
  const canvas = renderer.domElement;
  canvas.style.cssText = "position:absolute;inset:0;width:100%;height:100%;display:block";

  const scene = new THREE.Scene();
  const pmrem = new THREE.PMREMGenerator(renderer);
  const envTexture = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environment = envTexture;
  scene.environmentIntensity = 0.3;

  const key = new THREE.DirectionalLight(0xffdcb8, 3.0);
  key.position.set(-1.4, 2.0, 2.2);
  const fill = new THREE.DirectionalLight(0xc4d6ff, 0.45);
  fill.position.set(1.8, 0.9, 1.6);
  const rim = new THREE.DirectionalLight(0xffc68a, 2.8);
  rim.position.set(1.2, 2.0, -2.0);
  const rim2 = new THREE.DirectionalLight(0x9fbcff, 1.8);
  rim2.position.set(-1.4, 1.6, -1.8);
  scene.add(key, fill, rim, rim2, new THREE.HemisphereLight(0xfff4e6, 0x1a1a22, 0.25));

  let rig: GuideRig;
  try {
    rig = rigGuide(await loadModel(options.url));
  } catch (error) {
    renderer.dispose();
    pmrem.dispose();
    throw error;
  }
  rig.root.rotation.y = options.yaw ?? -0.18;
  scene.add(rig.root);

  // Camera framing.
  const camera = new THREE.PerspectiveCamera(22, 1, 0.05, 20);
  const headY = rig.headHeight;
  const frame = () => {
    const w = host.clientWidth || 1;
    const h = host.clientHeight || 1;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    const span = options.framing === "bust" ? 0.8 : 1.4;
    const targetY = headY + 0.3 - span / 2;
    const half = THREE.MathUtils.degToRad(camera.fov / 2);
    const distV = span / 2 / Math.tan(half);
    const distH = (options.framing === "bust" ? 0.34 : 0.42) / (Math.tan(half) * camera.aspect);
    const dist = Math.max(distV, distH);
    camera.position.set(0, targetY + 0.05, dist);
    camera.lookAt(0, targetY, 0);
    camera.updateProjectionMatrix();
  };
  frame();
  host.appendChild(canvas);

  // Gaze follows the pointer gently.
  const pointer = { x: 0, y: 0, tx: 0, ty: 0 };
  const onPointer = (e: PointerEvent) => {
    const r = host.getBoundingClientRect();
    pointer.tx = THREE.MathUtils.clamp(((e.clientX - (r.left + r.width / 2)) / window.innerWidth) * 2, -1, 1);
    pointer.ty = THREE.MathUtils.clamp(((e.clientY - (r.top + r.height * 0.3)) / window.innerHeight) * 2, -1, 1);
  };
  window.addEventListener("pointermove", onPointer, { passive: true });

  let visible = true;
  const io = new IntersectionObserver(([entry]) => (visible = entry.isIntersecting));
  io.observe(host);
  const ro = new ResizeObserver(frame);
  ro.observe(host);

  let last = performance.now();
  let raf = 0;
  let cost = 0;
  let skip = false;
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const gaze = new THREE.Vector3();
  const tick = () => {
    raf = requestAnimationFrame(tick);
    // On slow devices, render every other frame (30 fps) to keep the page responsive.
    skip = cost > 22 ? !skip : false;
    if (skip) return;
    const now = performance.now();
    const dt = Math.min((now - last) / 1000, 0.05);
    last = now;
    if (!visible || document.hidden) return;
    pointer.x += (pointer.tx - pointer.x) * Math.min(1, dt * 2.5);
    pointer.y += (pointer.ty - pointer.y) * Math.min(1, dt * 2.5);
    gaze.set(camera.position.x + pointer.x * 1.6, headY - pointer.y * 0.9, camera.position.z);
    rig.update(dt, { level: options.level(), listening: options.listening(), thinking: false, gaze, motion: reduced ? 0.3 : 1 });
    renderer.render(scene, camera);
    cost += (performance.now() - now - cost) * 0.1;
  };
  rig.update(0.016, { level: 0, listening: false, thinking: false, gaze: camera.position, motion: 1 });
  // Shaders compile off the main thread where the browser allows, so the portal stays responsive.
  await renderer.compileAsync(scene, camera).catch(() => {});
  renderer.render(scene, camera);
  options.onReady();
  tick();

  return () => {
    cancelAnimationFrame(raf);
    window.removeEventListener("pointermove", onPointer);
    io.disconnect();
    ro.disconnect();
    scene.remove(rig.root);
    envTexture.dispose();
    pmrem.dispose();
    renderer.dispose();
    renderer.forceContextLoss();
    canvas.remove();
  };
}
