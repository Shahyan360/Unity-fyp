import { body, clientKey, fail, handle, json } from "@/lib/api";
import { EMAIL, cleanName, hashPassword, issueSession, limited, passwordProblem, publicUser, recordFailure, summarise } from "@/lib/auth";
import { getStore } from "@/lib/db";

export const POST = handle(async (request: Request) => {
  const payload = await body(request);
  const name = cleanName(payload.name);
  const email = String(payload.email ?? "").trim().toLowerCase();
  if (!name) return fail("Tell us what to call you.", 400);
  if (email.length > 254 || !EMAIL.test(email)) return fail("Enter a valid email address.", 400);
  const problem = passwordProblem(payload.password);
  if (problem) return fail(problem, 400);
  const key = clientKey(request, "signup");
  if (limited(key)) return fail("Too many attempts. Please wait a few minutes.", 429);
  const user = await getStore().createUser(name, email, await hashPassword(payload.password as string));
  if (!user) {
    recordFailure(key);
    return fail("An account with this email already exists. Sign in instead.", 409);
  }
  await issueSession(user);
  return json({ user: publicUser(user), progress: summarise([]) }, 201);
});
