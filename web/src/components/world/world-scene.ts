import * as THREE from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js";
import { loadModel, prepareMaterials, standGuide } from "@/components/guide/avatar-scene";
import type { World3D } from "@/lib/worlds3d";

export type WorldMode = "talk" | "explore";

export interface WorldOptions {
  config: World3D;
  accent: string;
  guideUrl: string;
  /** Exhibit names to mark in the world, in display order. */
  exhibits: string[];
  onHotspot: (name: string) => void;
  onReady: () => void;
}

export interface WorldHandle {
  setMode: (mode: WorldMode) => void;
  focus: (name: string) => void;
  setGuide: (url: string) => void;
  dispose: () => void;
}

interface SceneJson {
  materials: { name: string; color: number[]; opacity: number; metal: number; rough: number; emissive: number[] }[];
  groups: { mesh: string; mat: number; m: number[] }[];
  lights: { type: string; color: number[]; intensity: number; range: number; pos: number[] }[];
}

const v3 = (a: number[]) => new THREE.Vector3(a[0], a[1], a[2]);
const ease = (t: number) => (t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2);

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

export async function mountWorld(host: HTMLElement, options: WorldOptions): Promise<WorldHandle> {
  const { config } = options;
  const lowEnd = (navigator.hardwareConcurrency ?? 8) <= 4 || /Mobi|Android/i.test(navigator.userAgent);
  const renderer = new THREE.WebGLRenderer({ antialias: !lowEnd, powerPreference: "high-performance" });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, lowEnd ? 1 : 1.25));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.AgXToneMapping;
  renderer.toneMappingExposure = config.exposure;
  renderer.shadowMap.enabled = !lowEnd && config.outdoor;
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

  if (config.sun) {
    const sun = new THREE.DirectionalLight(config.sun.color, config.sun.intensity);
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
    for (const group of data.groups) {
      if (!geometries.has(group.mesh)) geometries.set(group.mesh, primitive(group.mesh));
      const count = group.m.length / 16;
      const mesh = new THREE.InstancedMesh(geometries.get(group.mesh)!, materials[group.mat], count);
      for (let i = 0; i < count; i++) mesh.setMatrixAt(i, matrix.fromArray(group.m, i * 16));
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

  // Exhibits without a model in the scene get a plinth.
  const accent = new THREE.Color(options.accent);
  const hotspots = options.exhibits
    .map((name) => ({ name, pos: config.hotspots[name] ? v3(config.hotspots[name]) : null }))
    .filter((h): h is { name: string; pos: THREE.Vector3 } => Boolean(h.pos));
  const spinning: THREE.Object3D[] = [];
  if (config.standins === "holo") {
    for (const h of hotspots) {
      const model = hologram(h.name, accent);
      model.position.copy(h.pos).setY(h.pos.y - 0.35);
      content.add(model);
      spinning.push(model);
    }
  } else if (!config.scene) {
    for (const h of hotspots) {
      const p = plinth(h.name, accent);
      p.position.set(h.pos.x, 0, h.pos.z);
      p.lookAt(config.spawn.pos[0], 0, config.spawn.pos[2]);
      content.add(p);
    }
  }

  /* --------------------------------------------------------- the guide -- */
  let guide: { root: THREE.Object3D; head: THREE.Object3D | null; neck: THREE.Object3D | null; spine: THREE.Object3D | null; base: Map<THREE.Object3D, THREE.Quaternion> } | null = null;
  let guideToken = 0;
  const placeGuide = async (url: string) => {
    const token = ++guideToken;
    try {
      const model = await loadModel(url);
      if (token !== guideToken) return;
      prepareMaterials(model);
      const stood = standGuide(model);
      model.traverse((o) => ((o as THREE.Mesh).isMesh && (o.castShadow = renderer.shadowMap.enabled)));
      stood.root.position.copy(v3(config.guide.pos));
      stood.root.lookAt(config.guide.faceTo[0], 0, config.guide.faceTo[2]);
      if (guide) scene.remove(guide.root);
      const bones = [stood.head, stood.neck, stood.spine].filter(Boolean) as THREE.Object3D[];
      guide = { ...stood, base: new Map(bones.map((b) => [b, b.quaternion.clone()])) };
      guide.root.visible = mode === "explore";
      scene.add(guide.root);
    } catch (error) {
      console.warn("Guide model unavailable in world view", error);
    }
  };
  void placeGuide(options.guideUrl);

  /* ------------------------------------------------------------ camera -- */
  const camera = new THREE.PerspectiveCamera(55, 1, 0.1, 900);
  let mode: WorldMode = "talk";
  const eye = v3(config.talk.pos);
  let yaw = 0;
  let pitch = 0;
  const setLook = (from: THREE.Vector3, to: THREE.Vector3) => {
    const d = to.clone().sub(from);
    yaw = Math.atan2(-d.x, -d.z);
    pitch = Math.atan2(d.y, Math.hypot(d.x, d.z));
  };
  setLook(eye, v3(config.talk.look));
  let tween: { from: THREE.Vector3; to: THREE.Vector3; yaw0: number; yaw1: number; pitch0: number; pitch1: number; t: number; dur: number } | null = null;
  const flyTo = (pos: THREE.Vector3, look: THREE.Vector3, dur = 1.4) => {
    const d = look.clone().sub(pos);
    let yaw1 = Math.atan2(-d.x, -d.z);
    while (yaw1 - yaw > Math.PI) yaw1 -= Math.PI * 2;
    while (yaw1 - yaw < -Math.PI) yaw1 += Math.PI * 2;
    tween = { from: eye.clone(), to: pos.clone(), yaw0: yaw, yaw1, pitch0: pitch, pitch1: Math.atan2(d.y, Math.hypot(d.x, d.z)), t: 0, dur };
  };

  const frame = () => {
    const w = host.clientWidth || 1;
    const h = host.clientHeight || 1;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    camera.fov = w / h < 1 ? 68 : 55;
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
    el.style.cssText = "position:absolute;left:0;top:0;pointer-events:auto;display:none;align-items:center;gap:8px;padding:6px 12px 6px 8px;border-radius:999px;" +
      "background:rgba(12,12,18,.62);backdrop-filter:blur(10px);-webkit-backdrop-filter:blur(10px);border:1px solid rgba(255,255,255,.18);color:#f6f1e8;" +
      "font:600 12px/1.1 system-ui,sans-serif;white-space:nowrap;cursor:pointer;transition:background .2s,border-color .2s;will-change:transform";
    el.innerHTML = `<span style="position:relative;width:10px;height:10px;border-radius:50%;background:${options.accent};box-shadow:0 0 12px ${options.accent}"><span class="animate-ping" style="position:absolute;inset:0;border-radius:50%;background:${options.accent};opacity:.6"></span></span>`;
    el.append(h.name);
    el.addEventListener("mouseenter", () => (el.style.borderColor = options.accent));
    el.addEventListener("mouseleave", () => (el.style.borderColor = "rgba(255,255,255,.18)"));
    el.addEventListener("click", (e) => {
      e.stopPropagation();
      focus(h.name);
      options.onHotspot(h.name);
    });
    layer.appendChild(el);
    return { ...h, el };
  });
  const projected = new THREE.Vector3();
  const updateMarkers = () => {
    for (const m of markers) {
      projected.copy(m.pos).project(camera);
      const distance = m.pos.distanceTo(eye);
      const show = mode === "explore" && projected.z < 1 && Math.abs(projected.x) < 1.1 && Math.abs(projected.y) < 1.1 && distance < 70;
      m.el.style.display = show ? "inline-flex" : "none";
      if (!show) continue;
      const x = (projected.x * 0.5 + 0.5) * host.clientWidth;
      const y = (-projected.y * 0.5 + 0.5) * host.clientHeight;
      const s = THREE.MathUtils.clamp(9 / distance, 0.75, 1.1);
      m.el.style.transform = `translate(${x}px, ${y}px) translate(-12px, -50%) scale(${s})`;
      m.el.style.zIndex = String(1000 - Math.round(distance));
    }
  };

  /* ---------------------------------------------------------- controls -- */
  const keys = new Set<string>();
  const target = { pos: null as THREE.Vector3 | null };
  const drag = { active: false, x: 0, y: 0, moved: 0, id: -1 };
  const raycaster = new THREE.Raycaster();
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
    if (drag.moved > 6) return;
    // A tap walks to that spot.
    const r = canvas.getBoundingClientRect();
    raycaster.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), camera);
    const hit = raycaster.ray.intersectPlane(floor, new THREE.Vector3());
    if (hit && hit.distanceTo(eye) < 60) {
      target.pos = clampToBounds(hit.setY(1.65));
      tween = null;
    }
  };
  const typing = () => {
    const el = document.activeElement as HTMLElement | null;
    return !!el && (el.tagName === "INPUT" || el.tagName === "TEXTAREA" || el.isContentEditable);
  };
  const onKey = (e: KeyboardEvent) => {
    if (mode !== "explore" || typing()) return;
    const k = e.key.toLowerCase();
    if (["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright", "shift", "q", "e"].includes(k)) {
      if (e.type === "keydown") {
        keys.add(k);
        target.pos = null;
        tween = null;
        if (k.startsWith("arrow")) e.preventDefault();
      } else keys.delete(k);
    }
  };
  const onKeyUp = (e: KeyboardEvent) => keys.delete(e.key.toLowerCase());
  const onWheel = (e: WheelEvent) => {
    if (mode !== "explore") return;
    e.preventDefault();
    const forward = new THREE.Vector3(-Math.sin(yaw), 0, -Math.cos(yaw));
    target.pos = clampToBounds(eye.clone().addScaledVector(forward, -Math.sign(e.deltaY) * 2.5).setY(1.65));
  };
  canvas.addEventListener("pointerdown", onDown);
  canvas.addEventListener("pointermove", onMove);
  canvas.addEventListener("pointerup", onUp);
  canvas.addEventListener("pointercancel", onUp);
  canvas.addEventListener("wheel", onWheel, { passive: false });
  window.addEventListener("keydown", onKey);
  window.addEventListener("keyup", onKeyUp);
  window.addEventListener("blur", () => keys.clear());

  function focus(name: string) {
    const h = hotspots.find((x) => x.name === name);
    if (!h) return;
    const away = eye.clone().sub(h.pos).setY(0);
    if (away.lengthSq() < 0.01) away.set(0, 0, 1);
    const dist = config.outdoor ? 9 : 3;
    const pos = clampToBounds(h.pos.clone().add(away.normalize().multiplyScalar(dist)).setY(config.outdoor ? 2.2 : 1.6));
    target.pos = null;
    flyTo(pos, h.pos, 1.6);
  }

  /* -------------------------------------------------------------- loop -- */
  let visible = true;
  const io = new IntersectionObserver(([entry]) => (visible = entry.isIntersecting));
  io.observe(host);
  const ro = new ResizeObserver(frame);
  ro.observe(host);
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  let last = performance.now();
  let t = 0;
  let raf = 0;
  let cost = 0;
  let skip = false;
  const look = new THREE.Vector3();
  const tmp = new THREE.Vector3();
  const headQ = new THREE.Quaternion();

  const tick = () => {
    raf = requestAnimationFrame(tick);
    skip = cost > 20 ? !skip : false;
    if (skip) return;
    const now = performance.now();
    const dt = Math.min((now - last) / 1000, 0.06);
    last = now;
    if (!visible || document.hidden) return;
    t += dt;

    if (tween) {
      tween.t = Math.min(1, tween.t + dt / tween.dur);
      const k = ease(tween.t);
      eye.lerpVectors(tween.from, tween.to, k);
      yaw = tween.yaw0 + (tween.yaw1 - tween.yaw0) * k;
      pitch = tween.pitch0 + (tween.pitch1 - tween.pitch0) * k;
      if (tween.t >= 1) tween = null;
    } else if (mode === "talk") {
      // A slow establishing drift keeps the world alive behind the conversation.
      const base = v3(config.talk.pos);
      const sway = reduced ? 0 : 1;
      eye.set(base.x + Math.sin(t * 0.07) * 1.2 * sway, base.y + Math.sin(t * 0.11) * 0.15 * sway, base.z + Math.cos(t * 0.05) * 0.6 * sway);
      setLook(eye, v3(config.talk.look));
    } else {
      const forward = new THREE.Vector3(-Math.sin(yaw), 0, -Math.cos(yaw));
      const right = new THREE.Vector3(-forward.z, 0, forward.x);
      const move = new THREE.Vector3();
      if (keys.has("w") || keys.has("arrowup")) move.add(forward);
      if (keys.has("s") || keys.has("arrowdown")) move.sub(forward);
      if (keys.has("d")) move.add(right);
      if (keys.has("a")) move.sub(right);
      if (keys.has("arrowleft") || keys.has("q")) yaw += dt * 1.6;
      if (keys.has("arrowright") || keys.has("e")) yaw -= dt * 1.6;
      const speed = (keys.has("shift") ? 9 : 4.2) * (config.outdoor ? 1 : 0.55);
      if (move.lengthSq() > 0) eye.addScaledVector(move.normalize(), speed * dt);
      else if (target.pos) {
        tmp.copy(target.pos).sub(eye);
        tmp.y = 0;
        const d = tmp.length();
        if (d < 0.08) target.pos = null;
        else eye.addScaledVector(tmp.normalize(), Math.min(d, Math.max(1.2, d * 2.2) * dt * (config.outdoor ? 1.4 : 0.8)));
      }
      eye.y += ((config.outdoor ? 1.65 : 1.6) - eye.y) * Math.min(1, dt * 3);
      for (const [x, z, r] of config.blockers ?? []) {
        tmp.set(eye.x - x, 0, eye.z - z);
        if (tmp.length() < r) eye.set(x + (tmp.x / (tmp.length() || 1)) * r, eye.y, z + (tmp.z / (tmp.length() || 1)) * r);
      }
      clampToBounds(eye);
    }

    for (const s of spinning) s.rotation.y += dt * 0.5;
    camera.position.copy(eye);
    look.set(eye.x - Math.sin(yaw) * Math.cos(pitch), eye.y + Math.sin(pitch), eye.z - Math.cos(yaw) * Math.cos(pitch));
    camera.lookAt(look);

    // The guide breathes and turns its head toward you.
    if (guide && guide.root.visible) {
      for (const [b, q] of guide.base) b.quaternion.copy(q);
      if (guide.spine) guide.spine.rotateX(Math.sin(t * 1.5) * 0.012);
      if (guide.head) {
        guide.root.worldToLocal(tmp.copy(eye));
        const turn = THREE.MathUtils.clamp(Math.atan2(tmp.x, tmp.z), -0.9, 0.9);
        headQ.setFromAxisAngle(new THREE.Vector3(0, 1, 0), turn * 0.6);
        guide.head.parent?.updateMatrixWorld(true);
        const parentQ = guide.head.parent!.getWorldQuaternion(new THREE.Quaternion());
        const rootQ = guide.root.getWorldQuaternion(new THREE.Quaternion());
        const worldTurn = rootQ.clone().multiply(headQ).multiply(rootQ.clone().invert());
        guide.head.quaternion.premultiply(parentQ.clone().invert().multiply(worldTurn).multiply(parentQ));
      }
    }

    renderer.render(scene, camera);
    updateMarkers();
    cost += (performance.now() - now - cost) * 0.1;
  };
  renderer.render(scene, camera);
  options.onReady();
  tick();

  const setMode = (next: WorldMode) => {
    if (next === mode) return;
    mode = next;
    keys.clear();
    target.pos = null;
    canvas.style.cursor = mode === "explore" ? "grab" : "";
    canvas.style.touchAction = mode === "explore" ? "none" : "";
    if (guide) guide.root.visible = mode === "explore";
    if (mode === "explore") flyTo(v3(config.spawn.pos), v3(config.spawn.look), 1.6);
    else flyTo(v3(config.talk.pos), v3(config.talk.look), 1.4);
  };

  return {
    setMode,
    focus,
    setGuide: (url) => void placeGuide(url),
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
      scene.traverse((o) => {
        const mesh = o as THREE.Mesh;
        if (mesh.isMesh) {
          mesh.geometry?.dispose();
          (Array.isArray(mesh.material) ? mesh.material : [mesh.material]).forEach((m) => m?.dispose());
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
