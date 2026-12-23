import Link from "next/link";
import { Logo } from "@/components/Brand";
import { REPO_URL } from "@/lib/content";

export function Footer() {
  return (
    <footer className="border-t border-line">
      <div className="mx-auto flex max-w-7xl flex-col gap-10 px-6 py-14 md:flex-row md:items-start md:justify-between">
        <div className="max-w-sm">
          <Logo />
          <p className="mt-4 text-sm leading-relaxed text-mute">
            Embodied AI: a multi-scenario 3D virtual assistant with intelligent interaction and environmental navigation. Final Year Project FYP-F25-35.
          </p>
        </div>
        <div className="grid grid-cols-2 gap-10 text-sm sm:grid-cols-3">
          <div className="space-y-3">
            <p className="font-semibold">Explore</p>
            <Link href="/app" className="block text-mute hover:text-paper">Your worlds</Link>
            <Link href="/#guides" className="block text-mute hover:text-paper">Guides</Link>
            <Link href="/download" className="block text-mute hover:text-paper">Desktop app</Link>
          </div>
          <div className="space-y-3">
            <p className="font-semibold">Account</p>
            <Link href="/signup" className="block text-mute hover:text-paper">Create account</Link>
            <Link href="/login" className="block text-mute hover:text-paper">Sign in</Link>
            <Link href="/app/settings" className="block text-mute hover:text-paper">Settings</Link>
          </div>
          <div className="space-y-3">
            <p className="font-semibold">Project</p>
            <Link href="/privacy" className="block text-mute hover:text-paper">Privacy</Link>
            <a href={REPO_URL} className="block text-mute hover:text-paper" target="_blank" rel="noreferrer">Source code</a>
          </div>
        </div>
      </div>
      <div className="border-t border-line py-6 text-center text-xs text-mute">
        Characters are fictional guides. Historical scenes are interpretive reconstructions; museum objects are digital replicas.
      </div>
    </footer>
  );
}
