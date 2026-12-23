import Link from "next/link";
import { Logo } from "@/components/Brand";

export function AccountsUnavailable({ message }: { message: string }) {
  return (
    <main className="grid min-h-svh place-items-center px-6">
      <div className="glass max-w-lg rounded-3xl p-10 text-center">
        <Logo className="justify-center" />
        <h1 className="display mt-8 text-3xl font-light">Accounts are being set up</h1>
        <p className="mt-4 text-paper/65">{message}</p>
        <Link href="/" className="mt-8 inline-flex rounded-full bg-paper px-6 py-3 font-semibold text-ink">Back to home</Link>
      </div>
    </main>
  );
}
