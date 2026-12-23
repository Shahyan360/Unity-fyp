import { body, fail, handle, json } from "@/lib/api";
import { checkPassword, cleanName, clearSession, currentUser, publicUser, summarise } from "@/lib/auth";
import { getStore } from "@/lib/db";

export const GET = handle(async () => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  return json({ user: publicUser(user), progress: summarise(await getStore().events(user.id)) });
});

export const PATCH = handle(async (request: Request) => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  const payload = await body(request);
  const fields: { name?: string; preferences?: Record<string, unknown> } = {};
  if ("name" in payload) {
    const name = cleanName(payload.name);
    if (!name) return fail("Your name can't be empty.", 400);
    fields.name = name;
  }
  if ("preferences" in payload) {
    const preferences = payload.preferences;
    if (!preferences || typeof preferences !== "object" || Array.isArray(preferences)) return fail("Preferences must be an object.", 400);
    const merged = { ...user.preferences, ...(preferences as Record<string, unknown>) };
    if (JSON.stringify(merged).length > 4000) return fail("Preferences are too large.", 400);
    fields.preferences = merged;
  }
  const updated = await getStore().updateUser(user.id, fields);
  return json({ user: publicUser(updated!) });
});

export const DELETE = handle(async (request: Request) => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  const { password } = await body(request);
  if (typeof password !== "string" || !(await checkPassword(password, user.password_hash)))
    return fail("Your password is not correct.", 403);
  await getStore().deleteUser(user.id);
  await clearSession();
  return json({ deleted: true });
});
