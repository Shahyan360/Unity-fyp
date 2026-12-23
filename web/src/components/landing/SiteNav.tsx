"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Menu, X } from "lucide-react";
import { Logo } from "@/components/Brand";

const links = [
  { href: "/#worlds", label: "Worlds" },
  { href: "/#guides", label: "Guides" },
  { href: "/#how", label: "How it works" },
  { href: "/#private", label: "Privacy" },
  { href: "/download", label: "Desktop app" },
];

export function SiteNav() {
  const [scrolled, setScrolled] = useState(false);
  const [open, setOpen] = useState(false);
  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 24);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);
  return (
    <header className={`fixed inset-x-0 top-0 z-50 transition-all duration-500 ${scrolled ? "py-3" : "py-5"}`}>
      <nav
        className={`mx-auto flex max-w-7xl items-center justify-between rounded-2xl px-4 py-2.5 transition-all duration-500 sm:px-6 ${
          scrolled ? "glass mx-3 shadow-2xl shadow-black/40 sm:mx-6 lg:mx-auto" : ""
        }`}
        aria-label="Main"
      >
        <Logo />
        <ul className="hidden items-center gap-1 lg:flex">
          {links.map((l) => (
            <li key={l.href}>
              <Link href={l.href} className="rounded-full px-4 py-2 text-sm text-paper/70 transition hover:bg-white/5 hover:text-paper">
                {l.label}
              </Link>
            </li>
          ))}
        </ul>
        <div className="hidden items-center gap-2 lg:flex">
          <Link href="/login" className="rounded-full px-4 py-2 text-sm text-paper/80 transition hover:text-paper">
            Sign in
          </Link>
          <Link
            href="/signup"
            className="rounded-full bg-paper px-5 py-2.5 text-sm font-semibold text-ink shadow-[0_0_30px_-5px_rgba(242,194,107,0.6)] transition hover:bg-white"
          >
            Start exploring
          </Link>
        </div>
        <button className="rounded-full p-2 lg:hidden" onClick={() => setOpen((v) => !v)} aria-expanded={open} aria-label="Toggle menu">
          {open ? <X className="size-5" /> : <Menu className="size-5" />}
        </button>
      </nav>
      {open && (
        <div className="glass mx-3 mt-2 rounded-2xl p-4 lg:hidden">
          {links.map((l) => (
            <Link key={l.href} href={l.href} onClick={() => setOpen(false)} className="block rounded-xl px-3 py-3 text-paper/80 hover:bg-white/5">
              {l.label}
            </Link>
          ))}
          <div className="mt-3 grid grid-cols-2 gap-2">
            <Link href="/login" className="rounded-xl border border-line px-4 py-3 text-center text-sm">Sign in</Link>
            <Link href="/signup" className="rounded-xl bg-paper px-4 py-3 text-center text-sm font-semibold text-ink">Get started</Link>
          </div>
        </div>
      )}
    </header>
  );
}
