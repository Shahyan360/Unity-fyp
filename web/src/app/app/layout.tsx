import { AppNav } from "@/components/app/AppNav";
import { AccountsUnavailable } from "@/components/app/Unavailable";
import { requireAccount } from "@/lib/session-user";

export default async function AppLayout({ children }: LayoutProps<"/app">) {
  const account = await requireAccount();
  if (account.kind === "unavailable") return <AccountsUnavailable message={account.message} />;
  return (
    <div className="min-h-svh">
      <AppNav name={account.user.name} email={account.user.email} />
      {children}
    </div>
  );
}
