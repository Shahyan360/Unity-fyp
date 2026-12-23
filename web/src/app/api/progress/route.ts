import { body, fail, handle, json } from "@/lib/api";
import { ALL_WORLD_IDS, currentUser, summarise } from "@/lib/auth";
import { getStore } from "@/lib/db";

const KINDS = ["visit", "conversation", "discovery"] as const;

export const GET = handle(async () => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  return json(summarise(await getStore().events(user.id)));
});

export const POST = handle(async (request: Request) => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  const payload = await body(request);
  const kind = String(payload.type ?? "") as (typeof KINDS)[number];
  const world = String(payload.world ?? "");
  const item = String(payload.item ?? "").replace(/\s+/g, " ").trim().slice(0, 80);
  if (!KINDS.includes(kind) || !(ALL_WORLD_IDS as readonly string[]).includes(world)) return fail("Unknown progress event.", 400);
  if (kind === "discovery" && !item) return fail("A discovery needs an item name.", 400);
  const store = getStore();
  const events = await store.events(user.id);
  if (!(kind === "discovery" && events.some((e) => e.kind === kind && e.world === world && e.item === item))) {
    await store.addEvent(user.id, kind, world, item);
    events.push({ kind, world, item, created_at: new Date().toISOString() });
  }
  return json(summarise(events));
});
