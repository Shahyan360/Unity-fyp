import type { Metadata } from "next";
import { requireAccount } from "@/lib/session-user";
import { SettingsPanels } from "@/components/app/SettingsPanels";

export const metadata: Metadata = { title: "Settings" };

export default async function SettingsPage() {
  const account = await requireAccount("/app/settings");
  if (account.kind !== "signed-in") return null;
  return (
    <main className="mx-auto max-w-3xl px-6 pb-24 pt-14">
      <h1 className="display text-5xl font-light">Settings</h1>
      <p className="mt-3 text-paper/60">Manage your account, how guides think and how they sound.</p>
      <SettingsPanels name={account.user.name} email={account.user.email} created={account.user.created_at} />
    </main>
  );
}
