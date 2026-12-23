import Link from "next/link";

export function Logo({ className = "" }: { className?: string }) {
  return (
    <Link href="/" className={`group inline-flex items-center gap-2.5 ${className}`} aria-label="Lumen home">
      <span className="relative grid size-8 place-items-center">
        <span className="orb absolute inset-0 rounded-full opacity-90 transition group-hover:scale-110" />
        <span className="relative size-2 rounded-full bg-white shadow-[0_0_12px_4px_rgba(255,236,190,0.9)]" />
      </span>
      <span className="display text-[1.4rem] font-medium tracking-tight">Lumen</span>
    </Link>
  );
}

export function Pill({ children, className = "" }: { children: React.ReactNode; className?: string }) {
  return (
    <span className={`glass inline-flex items-center gap-2 rounded-full px-3.5 py-1.5 text-xs font-medium tracking-wide text-paper/85 ${className}`}>
      {children}
    </span>
  );
}

export function LiveDot({ color = "#6fd3a0" }: { color?: string }) {
  return (
    <span className="relative inline-flex size-2">
      <span className="absolute inline-flex size-full animate-ping rounded-full opacity-60" style={{ background: color }} />
      <span className="relative inline-flex size-2 rounded-full" style={{ background: color }} />
    </span>
  );
}
