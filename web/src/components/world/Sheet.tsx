"use client";

import { motion } from "motion/react";
import { X } from "lucide-react";
import { useEffect, useId, useRef } from "react";

/**
 * Accessible drawer: a side panel on large screens and a bottom sheet on
 * phones. Traps focus, closes on Escape and returns focus where it was.
 */
export function Sheet({ title, kicker, onClose, children, footer, wide = false }: {
  title: string;
  kicker?: string;
  onClose: () => void;
  children: React.ReactNode;
  footer?: React.ReactNode;
  wide?: boolean;
}) {
  const id = useId();
  const panel = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);

  useEffect(() => {
    close.current = onClose;
  });

  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    const el = panel.current;
    const first = el?.querySelector<HTMLElement>("[data-autofocus]");
    if (first) first.focus();
    else el?.focus();
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.stopPropagation();
        close.current();
        return;
      }
      if (e.key !== "Tab" || !el) return;
      const items = [...el.querySelectorAll<HTMLElement>('a[href],button:not([disabled]),input:not([disabled]),select,textarea,[tabindex]:not([tabindex="-1"])')].filter((x) => x.offsetParent !== null);
      if (!items.length) return;
      const first = items[0];
      const last = items[items.length - 1];
      if (e.shiftKey && document.activeElement === first) {
        e.preventDefault();
        last.focus();
      } else if (!e.shiftKey && document.activeElement === last) {
        e.preventDefault();
        first.focus();
      }
    };
    document.addEventListener("keydown", onKey, true);
    return () => {
      document.removeEventListener("keydown", onKey, true);
      previous?.focus?.();
    };
  }, []);

  return (
    <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} transition={{ duration: 0.2 }} className="fixed inset-0 z-[85] bg-black/55 backdrop-blur-[2px]" onClick={onClose}>
      <motion.div
        ref={panel}
        role="dialog"
        aria-modal="true"
        aria-labelledby={id}
        tabIndex={-1}
        initial={{ y: 40, opacity: 0 }}
        animate={{ y: 0, opacity: 1 }}
        exit={{ y: 40, opacity: 0 }}
        transition={{ type: "spring", damping: 32, stiffness: 340 }}
        onClick={(e) => e.stopPropagation()}
        className={`panel sheet absolute inset-x-0 bottom-0 flex max-h-[88svh] flex-col overflow-hidden rounded-t-[1.75rem] outline-none sm:inset-x-auto sm:bottom-4 sm:right-4 sm:top-4 sm:max-h-none sm:rounded-[1.75rem] ${wide ? "sm:w-[34rem]" : "sm:w-[27rem]"}`}
      >
        <div className="flex items-start justify-between gap-4 border-b border-line px-6 pb-4 pt-5">
          <div>
            {kicker && <p className="text-[11px] font-semibold uppercase tracking-[0.22em] text-[var(--accent,#f2c26b)]">{kicker}</p>}
            <h2 id={id} className="display mt-1 text-2xl font-light leading-tight">{title}</h2>
          </div>
          <button data-autofocus onClick={onClose} className="grid size-11 shrink-0 place-items-center rounded-full text-paper/70 transition hover:bg-white/10 hover:text-paper" aria-label="Close">
            <X className="size-5" />
          </button>
        </div>
        <div className="scrollbar-thin flex-1 overflow-y-auto px-6 py-5">{children}</div>
        {footer && <div className="border-t border-line px-6 py-4">{footer}</div>}
      </motion.div>
    </motion.div>
  );
}

/** Two-to-four way choice styled as a segmented control (a radio group). */
export function Segmented<T extends string>({ label, value, options, onChange }: { label: string; value: T; options: { value: T; label: string }[]; onChange: (v: T) => void }) {
  const id = useId();
  return (
    <div role="radiogroup" aria-labelledby={id} className="mt-2">
      <span id={id} className="sr-only">{label}</span>
      <div className="flex rounded-full border border-line bg-black/25 p-1">
        {options.map((o) => (
          <button
            key={o.value}
            role="radio"
            aria-checked={value === o.value}
            onClick={() => onChange(o.value)}
            className={`min-h-10 flex-1 rounded-full px-3 text-sm font-medium transition ${value === o.value ? "bg-paper text-ink" : "text-paper/70 hover:text-paper"}`}
          >
            {o.label}
          </button>
        ))}
      </div>
    </div>
  );
}

export function Toggle({ label, detail, checked, onChange }: { label: string; detail?: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <button role="switch" aria-checked={checked} onClick={() => onChange(!checked)} className="flex w-full items-center justify-between gap-4 rounded-2xl px-1 py-2 text-left">
      <span>
        <span className="block text-sm font-medium">{label}</span>
        {detail && <span className="mt-0.5 block text-xs leading-relaxed text-paper/55">{detail}</span>}
      </span>
      <span className={`relative h-7 w-12 shrink-0 rounded-full transition ${checked ? "bg-[var(--accent,#f2c26b)]" : "bg-white/15"}`}>
        <span className={`absolute top-1 size-5 rounded-full bg-white shadow transition-all ${checked ? "left-6" : "left-1"}`} />
      </span>
    </button>
  );
}
