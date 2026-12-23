"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { ChevronDown, LogOut, Settings, Sparkles } from "lucide-react";
import { Logo } from "@/components/Brand";

export function AppNav({ name, email }: { name: string; email: string }) {
  const path = usePathname();
  const router = useRouter();
  const [open, setOpen] = useState(false);
  const menu = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const close = (e: MouseEvent) => { if (!menu.current?.contains(e.target as Node)) setOpen(false); };
    document.addEventListener("mousedown", close);
    return () => document.removeEventListener("mousedown", close);
  }, []);
  async function signOut() {
    await fetch("/api/auth/logout", { method: "POST" });
    router.replace("/");
    router.refresh();
  }
  const tab = (href: string, label: string) => (
    <Link href={href} className={`rounded-full px-4 py-2 text-sm transition ${path === href ? "bg-white/10 text-paper" : "text-paper/60 hover:text-paper"}`}>{label}</Link>
  );
  return (
    <header className="sticky top-0 z-40 border-b border-line bg-ink/70 backdrop-blur-xl">
      <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-6">
        <div className="flex items-center gap-6">
          <Logo />
          <nav className="hidden items-center gap-1 sm:flex">{tab("/app", "Worlds")}{tab("/app/settings", "Settings")}</nav>
        </div>
        <div className="relative" ref={menu}>
          <button onClick={() => setOpen((v) => !v)} className="flex items-center gap-2.5 rounded-full border border-line bg-white/[0.03] py-1.5 pl-1.5 pr-3 transition hover:bg-white/[0.07]" aria-expanded={open}>
            <span className="grid size-8 place-items-center rounded-full bg-gradient-to-br from-glow to-[#f2a65a] text-sm font-bold text-ink">{name.slice(0, 1).toUpperCase()}</span>
            <span className="hidden max-w-[10rem] truncate text-sm sm:block">{name}</span>
            <ChevronDown className="size-4 text-paper/50" />
          </button>
          {open && (
            <div className="glass absolute right-0 mt-2 w-64 overflow-hidden rounded-2xl p-1.5 shadow-2xl shadow-black/50">
              <div className="px-3 py-2.5">
                <p className="truncate text-sm font-semibold">{name}</p>
                <p className="truncate text-xs text-mute">{email}</p>
              </div>
              <div className="my-1 h-px bg-line" />
              <Link href="/app/settings" onClick={() => setOpen(false)} className="flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm hover:bg-white/5"><Settings className="size-4" /> Settings</Link>
              <Link href="/download" className="flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm hover:bg-white/5"><Sparkles className="size-4" /> Desktop app</Link>
              <button onClick={signOut} className="flex w-full items-center gap-2.5 rounded-xl px-3 py-2.5 text-left text-sm text-[#ffc2b8] hover:bg-white/5"><LogOut className="size-4" /> Sign out</button>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}
