import Link from "next/link";
import { Logo } from "@/components/Brand";

export default function NotFound() {
  return (
    <main className="relative isolate grid min-h-svh place-items-center overflow-hidden px-6 text-center">
      <div className="orb absolute left-1/2 top-1/3 -z-10 size-[420px] -translate-x-1/2 rounded-full opacity-20 blur-3xl" />
      <div>
        <Logo className="justify-center" />
        <p className="display mt-10 text-8xl font-light text-glow">404</p>
        <h1 className="display mt-4 text-3xl font-light">This path isn&apos;t on the map</h1>
        <p className="mx-auto mt-3 max-w-md text-paper/60">The page you were looking for doesn&apos;t exist or has moved.</p>
        <div className="mt-8 flex justify-center gap-3">
          <Link href="/" className="rounded-full bg-paper px-6 py-3 font-semibold text-ink">Back home</Link>
          <Link href="/" className="glass rounded-full px-6 py-3">Back to the portal</Link>
        </div>
      </div>
    </main>
  );
}
