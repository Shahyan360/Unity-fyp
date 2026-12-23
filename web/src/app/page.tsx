import { Portal } from "@/components/portal/Portal";
import { optionalAccount } from "@/lib/session-user";

export default async function Home() {
  const account = await optionalAccount();
  return <Portal name={account?.user.name ?? null} />;
}