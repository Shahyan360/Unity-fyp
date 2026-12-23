import { handle, json } from "@/lib/api";
import { clearSession, currentUser } from "@/lib/auth";
import { getStore } from "@/lib/db";

export const POST = handle(async (request: Request) => {
  if (new URL(request.url).searchParams.get("everywhere") === "1") {
    const user = await currentUser();
    if (user) await getStore().updateUser(user.id, { token_version: user.token_version + 1 });
  }
  await clearSession();
  return json({ signed_out: true });
});
