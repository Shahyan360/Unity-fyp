import "server-only";
import { createHash } from "node:crypto";
import bcrypt from "bcryptjs";
import { SignJWT, jwtVerify } from "jose";
import { cookies } from "next/headers";
import { getStore, type EventRecord, type UserRecord } from "./db";

export const SESSION_COOKIE = "lumen_session";
const SESSION_DAYS = 30;

function secret(): Uint8Array {
  let value = process.env.AUTH_SECRET || "";
  if (!value) {
    const database = process.env.DATABASE_URL || process.env.POSTGRES_URL || process.env.NEON_DATABASE_URL || "";
    // Without AUTH_SECRET, derive a deployment-private key from the database
    // credentials; in local development fall back to a fixed development key.
    value = database ? createHash("sha256").update("lumen-session:" + database).digest("hex") : "lumen-local-development-secret";
  }
  return new TextEncoder().encode(value);
}

export interface PublicUser {
  id: string;
  name: string;
  email: string;
  preferences: Record<string, unknown>;
  created_at: string;
}

export const publicUser = (u: UserRecord): PublicUser => ({
  id: u.id, name: u.name, email: u.email, preferences: u.preferences ?? {}, created_at: u.created_at,
});

export const hashPassword = (password: string) => bcrypt.hash(password, 11);
export const checkPassword = (password: string, hash: string) => bcrypt.compare(password, hash);
// Equalise timing for unknown emails.
let dummyHash: Promise<string> | null = null;
export const burnPasswordCheck = async (password: string) =>
  bcrypt.compare(password, await (dummyHash ??= bcrypt.hash("lumen-timing-equaliser", 11))).catch(() => false);

export async function issueSession(user: UserRecord) {
  const token = await new SignJWT({ v: user.token_version })
    .setProtectedHeader({ alg: "HS256" })
    .setSubject(user.id)
    .setIssuedAt()
    .setExpirationTime(`${SESSION_DAYS}d`)
    .sign(secret());
  (await cookies()).set(SESSION_COOKIE, token, {
    httpOnly: true, sameSite: "lax", secure: process.env.NODE_ENV === "production", path: "/", maxAge: SESSION_DAYS * 86400,
  });
}

export async function clearSession() {
  (await cookies()).delete(SESSION_COOKIE);
}

export async function currentUser(): Promise<UserRecord | null> {
  const token = (await cookies()).get(SESSION_COOKIE)?.value;
  if (!token) return null;
  try {
    const { payload } = await jwtVerify(token, secret(), { algorithms: ["HS256"] });
    if (!payload.sub) return null;
    const user = await getStore().userById(payload.sub);
    // A password change or "sign out everywhere" bumps token_version.
    if (!user || user.token_version !== payload.v) return null;
    return user;
  } catch {
    return null;
  }
}

export const EMAIL = /^[^@\s]{1,64}@[^@\s]{1,189}\.[^@\s]{2,63}$/;

export function passwordProblem(password: unknown): string {
  if (typeof password !== "string" || password.length < 8) return "Use a password with at least 8 characters.";
  if (password.length > 128) return "Use a password shorter than 128 characters.";
  if (/^\d+$/.test(password) || /^[a-zA-Z]+$/.test(password) || new Set(password).size < 4)
    return "Mix letters with numbers or symbols to make your password harder to guess.";
  return "";
}

export const cleanName = (value: unknown) => (typeof value === "string" ? value.replace(/\s+/g, " ").trim().slice(0, 60) : "");

// Best-effort, per-instance throttle for repeated failures.
const failures = new Map<string, number[]>();
export function limited(key: string) {
  const now = Date.now();
  const recent = (failures.get(key) ?? []).filter((t) => now - t < 10 * 60_000);
  failures.set(key, recent);
  return recent.length >= 8;
}
export function recordFailure(key: string) {
  failures.set(key, [...(failures.get(key) ?? []), Date.now()]);
}
export function clearFailures(key: string) {
  failures.delete(key);
}

export const EXPLORABLE = ["cafe", "classroom", "ancient_rome", "museum"] as const;
export const ALL_WORLD_IDS = ["general_assistant", ...EXPLORABLE] as const;

export interface Progress {
  worlds_visited: string[];
  conversations: Record<string, number>;
  total_conversations: number;
  discoveries: { world: string; item: string; at: string }[];
  discovery_count: number;
  streak_days: number;
  last_world: string;
  completion: number;
}

export function summarise(events: EventRecord[], timeZoneOffsetMinutes = 0): Progress {
  const visited = [...new Set(events.filter((e) => e.kind === "visit").map((e) => e.world))].sort();
  const conversations: Record<string, number> = Object.fromEntries(ALL_WORLD_IDS.map((w) => [w, 0]));
  for (const e of events) if (e.kind === "conversation" && e.world in conversations) conversations[e.world] += 1;
  const seen = new Set<string>();
  const discoveries = events
    .filter((e) => e.kind === "discovery")
    .filter((e) => (seen.has(e.world + e.item) ? false : (seen.add(e.world + e.item), true)))
    .map((e) => ({ world: e.world, item: e.item, at: e.created_at }));
  const day = (iso: string) => new Date(new Date(iso).getTime() - timeZoneOffsetMinutes * 60_000).toISOString().slice(0, 10);
  const days = new Set(events.map((e) => day(e.created_at)));
  let streak = 0;
  for (let cursor = Date.now(); days.has(day(new Date(cursor).toISOString())); cursor -= 86_400_000) streak += 1;
  return {
    worlds_visited: visited,
    conversations,
    total_conversations: Object.values(conversations).reduce((a, b) => a + b, 0),
    discoveries: discoveries.slice(-200),
    discovery_count: discoveries.length,
    streak_days: streak,
    last_world: events.at(-1)?.world ?? "",
    completion: Math.round((EXPLORABLE.filter((w) => visited.includes(w)).length / EXPLORABLE.length) * 100) / 100,
  };
}
