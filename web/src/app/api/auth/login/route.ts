import { body, clientKey, fail, handle, json } from "@/lib/api";
import { burnPasswordCheck, checkPassword, clearFailures, issueSession, limited, publicUser, recordFailure, summarise } from "@/lib/auth";
import { getStore } from "@/lib/db";

export const POST = handle(async (request: Request) => {
  const payload = await body(request);
  const email = String(payload.email ?? "").trim().toLowerCase();
  const password = typeof payload.password === "string" ? payload.password.slice(0, 256) : "";
  if (!email || !password) return fail("Enter your email and password.", 400);
  const key = clientKey(request, email);
  if (limited(key)) return fail("Too many attempts. Please wait a few minutes and try again.", 429);
  const store = getStore();
  const user = await store.userByEmail(email);
  let ok = false;
  if (user) ok = await checkPassword(password, user.password_hash);
  else await burnPasswordCheck(password);
  if (!user || !ok) {
    recordFailure(key);
    return fail("That email and password don't match an account.", 401);
  }
  clearFailures(key);
  await issueSession(user);
  return json({ user: publicUser(user), progress: summarise(await store.events(user.id)) });
});
