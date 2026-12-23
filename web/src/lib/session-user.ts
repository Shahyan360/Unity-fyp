import "server-only";
import { redirect } from "next/navigation";
import { cache } from "react";
import { currentUser, publicUser, summarise, type Progress, type PublicUser } from "./auth";
import { getStore, StoreUnavailableError } from "./db";

export type AccountState =
  | { kind: "signed-in"; user: PublicUser; progress: Progress }
  | { kind: "unavailable"; message: string };

/** Resolve the signed-in user for /app pages, or redirect to sign in. */
export const requireAccount = cache(async (next = "/app"): Promise<AccountState> => {
  try {
    const user = await currentUser();
    if (!user) redirect(`/login?next=${encodeURIComponent(next)}`);
    return { kind: "signed-in", user: publicUser(user), progress: summarise(await getStore().events(user.id)) };
  } catch (error) {
    if (error instanceof StoreUnavailableError) return { kind: "unavailable", message: error.message };
    throw error;
  }
});
