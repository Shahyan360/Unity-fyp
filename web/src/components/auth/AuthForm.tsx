"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { motion } from "motion/react";
import { ArrowRight, Eye, EyeOff, Loader2 } from "lucide-react";

type Mode = "login" | "signup";

function strength(password: string) {
  let score = 0;
  if (password.length >= 8) score++;
  if (password.length >= 12) score++;
  if (/[a-z]/.test(password) && /[A-Z]/.test(password)) score++;
  if (/\d/.test(password)) score++;
  if (/[^A-Za-z0-9]/.test(password)) score++;
  return Math.min(4, score);
}

export function AuthForm({ mode }: { mode: Mode }) {
  const router = useRouter();
  const params = useSearchParams();
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const score = strength(password);
  const next = params.get("next");
  const destination = next && next.startsWith("/app") ? next : "/app";

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const response = await fetch(`/api/auth/${mode}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(mode === "signup" ? { name, email, password } : { email, password }),
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.error || "Something went wrong. Please try again.");
      router.replace(destination);
      router.refresh();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
      setBusy(false);
    }
  }

  const field = "w-full rounded-2xl border border-line bg-white/[0.04] px-4 py-3.5 text-[15px] text-paper placeholder:text-paper/35 outline-none transition focus:border-glow/60 focus:bg-white/[0.06] focus:ring-4 focus:ring-glow/10";

  return (
    <motion.form initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.6 }} onSubmit={submit} className="w-full max-w-sm" noValidate>
      <h1 className="display text-4xl font-light">{mode === "signup" ? "Create your account" : "Welcome back"}</h1>
      <p className="mt-3 text-paper/60">
        {mode === "signup" ? "Your guides will remember your name, the worlds you visit and what you discover." : "Sign in to continue where you left off."}
      </p>
      <div className="mt-9 space-y-4">
        {mode === "signup" && (
          <label className="block">
            <span className="mb-1.5 block text-sm text-paper/70">What should we call you?</span>
            <input className={field} value={name} onChange={(e) => setName(e.target.value)} autoComplete="given-name" placeholder="Your first name" required maxLength={60} />
          </label>
        )}
        <label className="block">
          <span className="mb-1.5 block text-sm text-paper/70">Email</span>
          <input className={field} type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" placeholder="you@example.com" required />
        </label>
        <label className="block">
          <span className="mb-1.5 flex items-center justify-between text-sm text-paper/70">
            Password
            {mode === "signup" && password && (
              <span className="text-xs" style={{ color: ["#ef8a7a", "#ef8a7a", "#f2c26b", "#9bd88f", "#6fd3a0"][score] }}>
                {["Too weak", "Weak", "Fair", "Good", "Strong"][score]}
              </span>
            )}
          </span>
          <div className="relative">
            <input
              className={field + " pr-12"}
              type={show ? "text" : "password"}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete={mode === "signup" ? "new-password" : "current-password"}
              placeholder={mode === "signup" ? "At least 8 characters" : "Your password"}
              required
              minLength={mode === "signup" ? 8 : 1}
            />
            <button type="button" onClick={() => setShow((v) => !v)} className="absolute inset-y-0 right-0 grid w-12 place-items-center text-paper/50 hover:text-paper" aria-label={show ? "Hide password" : "Show password"}>
              {show ? <EyeOff className="size-4.5" /> : <Eye className="size-4.5" />}
            </button>
          </div>
          {mode === "signup" && (
            <div className="mt-2 flex gap-1.5" aria-hidden>
              {[0, 1, 2, 3].map((i) => (
                <span key={i} className="h-1 flex-1 rounded-full transition-colors" style={{ background: password && i < score ? ["#ef8a7a", "#f2c26b", "#9bd88f", "#6fd3a0"][score - 1] : "rgba(255,255,255,0.1)" }} />
              ))}
            </div>
          )}
        </label>
      </div>
      {error && (
        <p role="alert" className="mt-5 rounded-2xl border border-[#ef8a7a]/30 bg-[#ef8a7a]/10 px-4 py-3 text-sm text-[#ffc2b8]">
          {error}
        </p>
      )}
      <button
        type="submit"
        disabled={busy}
        className="group mt-7 inline-flex w-full items-center justify-center gap-2 rounded-2xl bg-paper px-6 py-4 font-semibold text-ink shadow-[0_0_40px_-10px_rgba(242,194,107,0.8)] transition hover:bg-white disabled:opacity-70"
      >
        {busy ? <Loader2 className="size-4 animate-spin" /> : null}
        {mode === "signup" ? "Create account" : "Sign in"}
        {!busy && <ArrowRight className="size-4 transition group-hover:translate-x-0.5" />}
      </button>
      <p className="mt-6 text-center text-sm text-paper/60">
        {mode === "signup" ? (
          <>Already have an account? <Link href="/login" className="font-medium text-paper underline-offset-4 hover:underline">Sign in</Link></>
        ) : (
          <>New to Lumen? <Link href="/signup" className="font-medium text-paper underline-offset-4 hover:underline">Create an account</Link></>
        )}
      </p>
      {mode === "signup" && (
        <p className="mt-6 text-center text-xs leading-relaxed text-mute">
          We store only your name, email, a salted password hash and your exploration progress. <Link href="/privacy" className="underline">Privacy</Link>
        </p>
      )}
    </motion.form>
  );
}
