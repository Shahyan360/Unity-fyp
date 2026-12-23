import { body, clientKey, fail, handle, json } from "@/lib/api";
import { checkPassword, currentUser, hashPassword, issueSession, limited, passwordProblem, recordFailure } from "@/lib/auth";
import { getStore } from "@/lib/db";

export const POST = handle(async (request: Request) => {
  const user = await currentUser();
  if (!user) return fail("Please sign in.", 401);
  const payload = await body(request);
  const problem = passwordProblem(payload.new_password);
  if (problem) return fail(problem, 400);
  const key = clientKey(request, "password:" + user.id);
  if (limited(key)) return fail("Too many attempts. Please wait a few minutes.", 429);
  if (typeof payload.current_password !== "string" || !(await checkPassword(payload.current_password, user.password_hash))) {
    recordFailure(key);
    return fail("Your current password is not correct.", 403);
  }
  // Bumping the version signs out every other device; this one gets a fresh session.
  const updated = await getStore().updateUser(user.id, {
    password_hash: await hashPassword(payload.new_password as string), token_version: user.token_version + 1,
  });
  await issueSession(updated!);
  return json({ changed: true });
});
