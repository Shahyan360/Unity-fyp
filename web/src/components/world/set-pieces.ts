import * as THREE from "three";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";

/**
 * Hand-built set pieces that the Unity scene conversion can't carry over
 * (prefab instances and custom meshes are skipped by the converter):
 * the Colosseum's arched façade, its crowd, the arena bout and an aqueduct.
 * Everything is procedural, instanced and free of third-party assets.
 */

export interface SetPiece {
  object: THREE.Object3D;
  /** Called every rendered frame; `reduced` freezes motion. */
  update?: (t: number, dt: number, reduced: boolean) => void;
  dispose: () => void;
}

const DEG = Math.PI / 180;

/** Collects geometries and materials so a set piece can free them in one go. */
function bag() {
  const items: { dispose: () => void }[] = [];
  return {
    add<T extends { dispose: () => void }>(x: T) {
      items.push(x);
      return x;
    },
    dispose: () => items.forEach((x) => x.dispose()),
  };
}

const stone = (hex: string, rough = 0.92) => new THREE.MeshStandardMaterial({ color: hex, roughness: rough, metalness: 0 });

/**
 * A wall bay with a round-headed opening, as one polygon (no holes, so it
 * triangulates cleanly): piers either side, the arch, and the spandrel above.
 * Width `w`, height `h`, centred on x, standing on y = 0, depth along z.
 * `open` is the opening's share of the width. Built at true size so the arch
 * stays round; instances only scale it slightly.
 */
function archBay(w: number, h: number, open: number, crownGap: number, depth: number, sill = 0) {
  const half = w / 2;
  const ow = (open * w) / 2;
  const spring = h - crownGap - ow;
  const s = new THREE.Shape();
  s.moveTo(-half, 0);
  s.lineTo(-ow, 0);
  s.lineTo(-ow, spring);
  s.absarc(0, spring, ow, Math.PI, 0, true);
  s.lineTo(ow, 0);
  s.lineTo(half, 0);
  s.lineTo(half, h);
  s.lineTo(-half, h);
  s.lineTo(-half, 0);
  const g = new THREE.ExtrudeGeometry(s, { depth, bevelEnabled: false, curveSegments: 12 });
  g.translate(0, 0, -depth / 2);
  if (sill > 0) {
    const parapet = new THREE.BoxGeometry(open * w, sill, depth * 0.7);
    parapet.translate(0, sill / 2, 0);
    const merged = mergeGeometries([g.toNonIndexed(), parapet.toNonIndexed()]);
    g.dispose();
    parapet.dispose();
    if (!merged) throw new Error("arch bay merge failed");
    return merged;
  }
  return g;
}

/* ================================================================ Rome == */

/** The amphitheatre's footprint: x = A·e·cos t, z = B·e·sin t, bays every 9°. */
export const COLOSSEUM = { a: 12.8, b: 8.9, bays: 40, entrance: 90 } as const;

/** Typical bay width around the ellipse (1.4 m at the ends of the long axis to 2 m at the sides). */
const BAY_W = 1.7;

const STORIES = [
  { e: 1.0, y0: 1.14, y1: 3.02, sill: 0 },
  { e: 0.9665, y0: 3.56, y1: 5.44, sill: 0.3 },
  { e: 0.9335, y0: 5.98, y1: 7.86, sill: 0.3 },
];

function ellipsePoint(e: number, deg: number) {
  return new THREE.Vector2(COLOSSEUM.a * e * Math.cos(deg * DEG), COLOSSEUM.b * e * Math.sin(deg * DEG));
}

/** Inward-facing yaw (an object's +z towards the arena) for a point on the ellipse. */
function inwardYaw(x: number, z: number) {
  const nx = -x / (COLOSSEUM.a * COLOSSEUM.a);
  const nz = -z / (COLOSSEUM.b * COLOSSEUM.b);
  return Math.atan2(nx, nz);
}

function colosseumArcade(shadows: boolean): SetPiece {
  const b = bag();
  const group = new THREE.Group();
  group.name = "colosseum-arcade";
  const travertine = b.add(stone("#d2c2a0"));
  // The corridor wall is shaded from outside (seen through the arches) and
  // light stone from inside, where it reads as the upper cavea.
  const corridor = b.add(stone("#6f5c46", 1));
  const cavea = b.add(stone("#c7b48f", 1));
  cavea.side = THREE.BackSide;

  const step = 360 / COLOSSEUM.bays;
  const matrix = new THREE.Matrix4();
  const q = new THREE.Quaternion();
  const tint = new THREE.Color();
  for (const [i, story] of STORIES.entries()) {
    const h = story.y1 - story.y0;
    const geometry = b.add(archBay(BAY_W, h, 0.62, 0.16, 0.5, story.sill));
    const bays: number[] = [];
    for (let k = 0; k < COLOSSEUM.bays; k++) {
      const mid = k * step + step / 2;
      // The ground-floor bays either side of the north axis are the open entrance.
      if (i === 0 && Math.abs(mid - COLOSSEUM.entrance) < step) continue;
      bays.push(k);
    }
    const mesh = new THREE.InstancedMesh(geometry, travertine, bays.length);
    bays.forEach((k, n) => {
      const p0 = ellipsePoint(story.e, k * step);
      const p1 = ellipsePoint(story.e, (k + 1) * step);
      const centre = p0.clone().add(p1).multiplyScalar(0.5);
      const dir = p1.clone().sub(p0);
      const width = dir.length();
      dir.normalize();
      q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), Math.atan2(dir.y, -dir.x));
      matrix.compose(new THREE.Vector3(centre.x, story.y0, centre.y), q, new THREE.Vector3(width / BAY_W, 1, 1));
      mesh.setMatrixAt(n, matrix);
      // Slight per-bay weathering so the façade doesn't read as one flat colour.
      const v = 0.9 + ((k * 37 + i * 11) % 13) / 100;
      mesh.setColorAt(n, tint.setRGB(v, v * 0.985, v * 0.96));
    });
    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
    mesh.computeBoundingSphere();
    mesh.castShadow = shadows;
    mesh.receiveShadow = true;
    group.add(mesh);
  }

  // The inner corridor wall: openings read as deep, shaded galleries rather than
  // windows onto the seats.
  // Cylinder angle θ maps to ellipse parameter t = 90° − θ, so the north
  // entrance (t = 90°) is θ = 0: leave a passage there on the ground floor.
  const gap = 9 * DEG;
  const wall = new THREE.Mesh(b.add(new THREE.CylinderGeometry(1, 1, 6.9, 96, 1, true, gap, Math.PI * 2 - gap * 2)), corridor);
  const above = new THREE.Mesh(b.add(new THREE.CylinderGeometry(1, 1, 4.9, 6, 1, true, -gap, gap * 2)), corridor);
  const inner = new THREE.Mesh(wall.geometry, cavea);
  const innerAbove = new THREE.Mesh(above.geometry, cavea);
  for (const [m, y] of [[wall, 1.14 + 6.9 / 2], [above, 3.14 + 4.9 / 2], [inner, 1.14 + 6.9 / 2], [innerAbove, 3.14 + 4.9 / 2]] as const) {
    m.scale.set(COLOSSEUM.a * 0.855, 1, COLOSSEUM.b * 0.855);
    m.position.y = y;
    m.receiveShadow = true;
    group.add(m);
  }

  return { object: group, dispose: b.dispose };
}

/** A seated crowd on the six tiers, with a ripple of people cheering. */
function colosseumCrowd(): SetPiece {
  const b = bag();
  const group = new THREE.Group();
  group.name = "colosseum-crowd";

  // Seated figure, front towards +z: torso, lap and lower legs, then a head.
  const torso = new THREE.CylinderGeometry(0.15, 0.2, 0.56, 9);
  torso.translate(0, 0.28, -0.04);
  const lap = new THREE.BoxGeometry(0.34, 0.14, 0.36);
  lap.translate(0, 0.07, 0.14);
  const shins = new THREE.BoxGeometry(0.3, 0.42, 0.12);
  shins.translate(0, -0.15, 0.3);
  const shoulders = new THREE.BoxGeometry(0.44, 0.12, 0.2);
  shoulders.translate(0, 0.52, -0.04);
  const merged = mergeGeometries([torso, lap, shins, shoulders].map((g) => g.toNonIndexed()));
  [torso, lap, shins, shoulders].forEach((g) => g.dispose());
  if (!merged) throw new Error("crowd figure merge failed");
  const body = b.add(merged);
  const head = b.add(new THREE.IcosahedronGeometry(0.105, 1));
  head.translate(0, 0.7, -0.03);

  const seats: { x: number; y: number; z: number; yaw: number }[] = [];
  let seed = 7;
  const rand = () => {
    seed = (seed * 16807) % 2147483647;
    return seed / 2147483647;
  };
  for (let t = 0; t < 6; t++) {
    const e = 0.449 + 0.0712 * t;
    const seatY = 1.03 + 0.38 * t + 0.13;
    const a = COLOSSEUM.a * e;
    const bb = COLOSSEUM.b * e;
    const perimeter = Math.PI * (3 * (a + bb) - Math.sqrt((3 * a + bb) * (a + 3 * bb)));
    const n = Math.floor(perimeter / 0.62);
    for (let i = 0; i < n; i++) {
      const deg = (i / n) * 360 + (t % 2) * (180 / n);
      if (Math.abs(deg - COLOSSEUM.entrance) < 11) continue; // the entrance aisle
      if (rand() > 0.74) continue; // empty seats
      const x = a * Math.cos(deg * DEG);
      const z = bb * Math.sin(deg * DEG);
      seats.push({ x, y: seatY, z, yaw: inwardYaw(x, z) + (rand() - 0.5) * 0.35 });
    }
  }

  const cloth = b.add(new THREE.MeshStandardMaterial({ roughness: 0.95 }));
  const skin = b.add(new THREE.MeshStandardMaterial({ roughness: 0.75 }));
  // Cheering: a shared clock and a per-person phase/strength, done on the GPU.
  const clock = { value: 0 };
  const cheer = new Float32Array(seats.length * 2);
  seats.forEach((_, i) => {
    cheer[i * 2] = rand() * Math.PI * 2;
    cheer[i * 2 + 1] = rand() < 0.22 ? 0.06 + rand() * 0.08 : 0;
  });
  const addCheer = (material: THREE.MeshStandardMaterial) => {
    material.onBeforeCompile = (shader) => {
      shader.uniforms.uTime = clock;
      shader.vertexShader = shader.vertexShader
        .replace("#include <common>", "#include <common>\nattribute vec2 aCheer;\nuniform float uTime;")
        .replace("#include <begin_vertex>", "#include <begin_vertex>\ntransformed.y += aCheer.y * max(0.0, sin(uTime * 3.1 + aCheer.x));");
    };
  };
  addCheer(cloth);
  addCheer(skin);
  const bodies = new THREE.InstancedMesh(body, cloth, seats.length);
  const heads = new THREE.InstancedMesh(head, skin, seats.length);
  body.setAttribute("aCheer", new THREE.InstancedBufferAttribute(cheer, 2));
  head.setAttribute("aCheer", new THREE.InstancedBufferAttribute(cheer, 2));

  const tunics = ["#e9e1cf", "#d9c7a3", "#b5562f", "#8a3a2a", "#6c7a4b", "#46607d", "#c49a3a", "#7b5a3c", "#efe9dc", "#9c8f7a"];
  const tones = ["#e8bd9c", "#d6a47f", "#b9825c", "#9a6646", "#7a4c33", "#f0cdb0"];
  const matrix = new THREE.Matrix4();
  const q = new THREE.Quaternion();
  const c = new THREE.Color();
  seats.forEach((s, i) => {
    q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), s.yaw);
    const scale = 0.92 + rand() * 0.16;
    matrix.compose(new THREE.Vector3(s.x, s.y, s.z), q, new THREE.Vector3(scale, scale, scale));
    bodies.setMatrixAt(i, matrix);
    heads.setMatrixAt(i, matrix);
    bodies.setColorAt(i, c.set(tunics[Math.floor(rand() * tunics.length)]));
    heads.setColorAt(i, c.set(tones[Math.floor(rand() * tones.length)]));
  });
  for (const m of [bodies, heads]) {
    m.instanceMatrix.needsUpdate = true;
    if (m.instanceColor) m.instanceColor.needsUpdate = true;
    m.computeBoundingSphere();
    m.frustumCulled = false; // the shader moves vertices; the crowd is always near the arena anyway
    group.add(m);
  }

  return {
    object: group,
    update: (t, _dt, reduced) => {
      clock.value = reduced ? 0 : t;
    },
    dispose: b.dispose,
  };
}

/** Two stylised fighters circling on the sand: a murmillo and a retiarius. */
function arenaBout(floorY: number): SetPiece {
  const b = bag();
  const group = new THREE.Group();
  group.name = "arena-bout";
  const skin = b.add(stone("#c8906a", 0.7));
  const linen = b.add(stone("#efe6d2", 0.95));
  const bronze = b.add(new THREE.MeshStandardMaterial({ color: "#b9853a", roughness: 0.38, metalness: 0.85 }));
  const steel = b.add(new THREE.MeshStandardMaterial({ color: "#c9ccd1", roughness: 0.3, metalness: 0.9 }));
  const red = b.add(stone("#8f2a1d", 0.7));
  const leather = b.add(stone("#5a3a24", 0.8));
  const cyl = b.add(new THREE.CylinderGeometry(1, 1, 1, 12));
  const ball = b.add(new THREE.SphereGeometry(1, 16, 12));
  const box = b.add(new THREE.BoxGeometry(1, 1, 1));

  const part = (geo: THREE.BufferGeometry, mat: THREE.Material, pos: [number, number, number], scale: [number, number, number], parent: THREE.Object3D) => {
    const m = new THREE.Mesh(geo, mat);
    m.position.set(...pos);
    m.scale.set(...scale);
    m.castShadow = true;
    parent.add(m);
    return m;
  };

  const fighter = (kind: "murmillo" | "retiarius") => {
    const root = new THREE.Group();
    const hips = new THREE.Group();
    hips.position.y = 0.92;
    root.add(hips);
    // legs
    for (const side of [-1, 1]) {
      part(cyl, skin, [side * 0.1, -0.46, 0], [0.065, 0.9, 0.065], hips);
      part(cyl, kind === "murmillo" ? bronze : leather, [side * 0.1, -0.62, 0.01], [0.075, 0.34, 0.075], hips); // greaves
    }
    part(cyl, linen, [0, 0.02, 0], [0.19, 0.2, 0.15], hips); // subligaculum
    part(cyl, leather, [0, 0.12, 0], [0.2, 0.06, 0.16], hips); // belt
    const chest = new THREE.Group();
    chest.position.y = 0.14;
    hips.add(chest);
    part(cyl, skin, [0, 0.27, 0], [0.17, 0.5, 0.13], chest);
    part(ball, skin, [0, 0.66, 0.01], [0.11, 0.125, 0.11], chest); // head
    // arms
    const left = new THREE.Group();
    left.position.set(-0.22, 0.48, 0);
    chest.add(left);
    part(cyl, kind === "retiarius" ? bronze : skin, [0, -0.25, 0], [0.05, 0.5, 0.05], left);
    const right = new THREE.Group();
    right.position.set(0.22, 0.48, 0);
    chest.add(right);
    part(cyl, kind === "murmillo" ? linen : skin, [0, -0.25, 0], [0.05, 0.5, 0.05], right);
    if (kind === "murmillo") {
      part(ball, bronze, [0, 0.67, 0.01], [0.135, 0.14, 0.14], chest); // helmet
      part(box, red, [0, 0.83, -0.02], [0.03, 0.12, 0.26], chest); // crest
      part(box, steel, [0, 0.66, 0.12], [0.16, 0.08, 0.03], chest); // visor grille
      part(box, red, [0.02, -0.42, 0.16], [0.5, 0.85, 0.05], left); // scutum
      part(box, bronze, [0.02, -0.42, 0.19], [0.1, 0.1, 0.04], left); // boss
      part(box, steel, [0, -0.52, 0.22], [0.03, 0.04, 0.42], right); // gladius
    } else {
      part(box, bronze, [-0.03, 0.08, 0], [0.12, 0.2, 0.18], left); // galerus shoulder guard
      const trident = new THREE.Group();
      trident.position.set(0, -0.5, 0.05);
      trident.rotation.x = -1.1;
      right.add(trident);
      part(cyl, leather, [0, 0.4, 0], [0.018, 1.9, 0.018], trident);
      for (const dx of [-0.07, 0, 0.07]) part(cyl, steel, [dx, 1.42, 0], [0.012, 0.18, 0.012], trident);
      part(box, steel, [0, 1.33, 0], [0.16, 0.02, 0.02], trident);
    }
    return { root, hips, chest, left, right };
  };

  const a = fighter("murmillo");
  const c = fighter("retiarius");
  group.add(a.root, c.root);
  group.position.y = floorY;

  const place = (t: number) => {
    const angle = t * 0.32;
    const r = 0.95 + Math.sin(t * 0.9) * 0.18;
    a.root.position.set(Math.cos(angle) * r, 0, Math.sin(angle) * r);
    c.root.position.set(-Math.cos(angle) * r, 0, -Math.sin(angle) * r);
    // Face each other (yaw only; lookAt would pitch them towards world y = 0).
    a.root.rotation.y = Math.atan2(c.root.position.x - a.root.position.x, c.root.position.z - a.root.position.z);
    c.root.rotation.y = a.root.rotation.y + Math.PI;
    const lunge = Math.max(0, Math.sin(t * 1.7));
    a.right.rotation.x = -1.2 - lunge * 0.5;
    a.left.rotation.x = -0.9;
    a.chest.rotation.x = 0.08 + lunge * 0.12;
    c.right.rotation.x = -0.9 + Math.max(0, Math.sin(t * 1.7 + 2.2)) * 0.35;
    c.left.rotation.x = -0.4;
    a.hips.position.y = 0.88 + Math.abs(Math.sin(t * 3.4)) * 0.03;
    c.hips.position.y = 0.88 + Math.abs(Math.sin(t * 3.4 + 1)) * 0.03;
  };
  place(1.2);

  return {
    object: group,
    update: (t, _dt, reduced) => {
      if (!reduced) place(t);
    },
    dispose: b.dispose,
  };
}

/** A two-tier gravity aqueduct crossing the countryside east of the city. */
function aqueduct(shadows: boolean): SetPiece {
  const b = bag();
  const group = new THREE.Group();
  group.name = "aqueduct";
  const brick = b.add(stone("#c9a27a"));
  const span = 4.6;
  const lowerH = 7.2;
  const upperH = 3.6;
  const lower = b.add(archBay(span, lowerH, 0.68, 0.5, 1.6));
  const upper = b.add(archBay(span, upperH, 0.6, 0.35, 1.3));
  const x = 45;
  const z0 = -44;
  const count = 21;
  const lm = new THREE.InstancedMesh(lower, brick, count);
  const um = new THREE.InstancedMesh(upper, brick, count);
  const matrix = new THREE.Matrix4();
  const q = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), Math.PI / 2);
  const c = new THREE.Color();
  for (let i = 0; i < count; i++) {
    const z = z0 + i * span;
    matrix.compose(new THREE.Vector3(x, 0, z), q, new THREE.Vector3(1, 1, 1));
    lm.setMatrixAt(i, matrix);
    matrix.compose(new THREE.Vector3(x, lowerH + 0.3, z), q, new THREE.Vector3(1, 1, 1));
    um.setMatrixAt(i, matrix);
    const v = 0.9 + ((i * 29) % 11) / 100;
    lm.setColorAt(i, c.setRGB(v, v * 0.97, v * 0.94));
    um.setColorAt(i, c.setRGB(v, v * 0.97, v * 0.94));
  }
  for (const m of [lm, um]) {
    m.instanceMatrix.needsUpdate = true;
    if (m.instanceColor) m.instanceColor.needsUpdate = true;
    m.computeBoundingSphere();
    m.castShadow = shadows;
    m.receiveShadow = true;
    group.add(m);
  }
  const length = count * span;
  const zc = z0 + length / 2 - span / 2;
  // String course between tiers, the covered water channel (specus) on top.
  const course = new THREE.Mesh(b.add(new THREE.BoxGeometry(1.9, 0.3, length)), brick);
  course.position.set(x, lowerH + 0.15, zc);
  const channel = new THREE.Mesh(b.add(new THREE.BoxGeometry(1.5, 0.9, length)), brick);
  channel.position.set(x, lowerH + 0.3 + upperH + 0.45, zc);
  const cap = new THREE.Mesh(b.add(new THREE.BoxGeometry(1.75, 0.16, length)), b.add(stone("#b48d68")));
  cap.position.set(x, lowerH + 0.3 + upperH + 0.98, zc);
  for (const m of [course, channel, cap]) {
    m.castShadow = shadows;
    m.receiveShadow = true;
    group.add(m);
  }
  return { object: group, dispose: b.dispose };
}

export function romeSetPieces(shadows: boolean): SetPiece[] {
  return [colosseumArcade(shadows), colosseumCrowd(), arenaBout(0.89), aqueduct(shadows)];
}
