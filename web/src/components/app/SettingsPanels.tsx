"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { useHydrated } from "@/lib/use-hydrated";
import { Check, Loader2 } from "lucide-react";
import { BROWSER_MODELS, browserModelChoice, probeDesktop, runtimeUrl, setBrowserModelChoice, setRuntimeUrl } from "@/lib/engine/engine";

function Card({ title, description, children }: { title: string; description?: string; children: React.ReactNode }) {
  return (
    <section className="glass mt-6 rounded-3xl p-6 sm:p-7">
      <h2 className="text-lg font-semibold">{title}</h2>
      {description && <p className="mt-1 text-sm text-paper/55">{description}</p>}
      <div className="mt-5">{children}</div>
    </section>
  );
}

const inputClass = "w-full rounded-xl border border-line bg-black/25 px-4 py-3 text-[15px] outline-none transition placeholder:text-paper/30 focus:border-white/25";

function useAction() {
  const [state, setState] = useState<{ busy: boolean; error: string; ok: string }>({ busy: false, error: "", ok: "" });
  async function run(fn: () => Promise<Response>, success: string) {
    setState({ busy: true, error: "", ok: "" });
    try {
      const response = await fn();
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.error || "Something went wrong. Please try again.");
      setState({ busy: false, error: "", ok: success });
      return data;
    } catch (error) {
      setState({ busy: false, error: (error as Error).message, ok: "" });
      return null;
    }
  }
  return { ...state, run };
}

function Feedback({ error, ok }: { error: string; ok: string }) {
  if (error) return <p className="text-sm text-[#ffc2b8]" role="alert">{error}</p>;
  if (ok) return <p className="inline-flex items-center gap-1.5 text-sm text-[#9be3bd]" role="status"><Check className="size-4" /> {ok}</p>;
  return null;
}

const send = (url: string, method: string, payload?: unknown) =>
  fetch(url, { method, headers: { "Content-Type": "application/json" }, body: payload ? JSON.stringify(payload) : undefined });

export function SettingsPanels({ name: initialName, email, created }: { name: string; email: string; created: string }) {
  const router = useRouter();
  const [name, setName] = useState(initialName);
  const profile = useAction();
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const password = useAction();
  const everywhere = useAction();
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deletePassword, setDeletePassword] = useState("");
  const remove = useAction();

  const hydrated = useHydrated();

  return (
    <>
      <Card title="Profile" description={`Signed in as ${email} · member since ${new Date(created).toLocaleDateString("en-GB", { month: "long", year: "numeric" })}`}>
        <form
          className="flex flex-col gap-3 sm:flex-row"
          onSubmit={async (e) => {
            e.preventDefault();
            if (await profile.run(() => send("/api/auth/me", "PATCH", { name }), "Name updated")) router.refresh();
          }}
        >
          <label className="sr-only" htmlFor="name">Name</label>
          <input id="name" value={name} onChange={(e) => setName(e.target.value)} maxLength={60} className={inputClass} autoComplete="name" />
          <button disabled={profile.busy || !name.trim() || name.trim() === initialName} className="inline-flex shrink-0 items-center justify-center gap-2 rounded-xl bg-paper px-5 py-3 text-sm font-semibold text-ink disabled:opacity-40">
            {profile.busy && <Loader2 className="size-4 animate-spin" />} Save
          </button>
        </form>
        <div className="mt-3"><Feedback error={profile.error} ok={profile.ok} /></div>
      </Card>

      <Card title="Password" description="Changing your password signs you out on every other device.">
        <form
          className="grid gap-3"
          onSubmit={async (e) => {
            e.preventDefault();
            if (await password.run(() => send("/api/auth/password", "POST", { current_password: current, new_password: next }), "Password changed")) {
              setCurrent("");
              setNext("");
            }
          }}
        >
          <input type="password" placeholder="Current password" value={current} onChange={(e) => setCurrent(e.target.value)} className={inputClass} autoComplete="current-password" aria-label="Current password" />
          <input type="password" placeholder="New password (8+ characters, not only letters)" value={next} onChange={(e) => setNext(e.target.value)} className={inputClass} autoComplete="new-password" aria-label="New password" />
          <div className="flex items-center gap-4">
            <button disabled={password.busy || !current || next.length < 8} className="inline-flex items-center gap-2 rounded-xl bg-paper px-5 py-3 text-sm font-semibold text-ink disabled:opacity-40">
              {password.busy && <Loader2 className="size-4 animate-spin" />} Change password
            </button>
            <Feedback error={password.error} ok={password.ok} />
          </div>
        </form>
      </Card>

      {hydrated && <AiSettings />}

      <Card title="Sessions">
        <div className="flex flex-wrap items-center gap-4">
          <button
            onClick={async () => {
              if (await everywhere.run(() => send("/api/auth/logout?everywhere=1", "POST"), "Signed out everywhere")) {
                router.replace("/login");
                router.refresh();
              }
            }}
            className="rounded-xl border border-line px-5 py-3 text-sm hover:bg-white/5"
          >
            Sign out of all devices
          </button>
          <Feedback error={everywhere.error} ok={everywhere.ok} />
        </div>
      </Card>

      <section className="mt-6 rounded-3xl border border-[#ff8a75]/25 bg-[#ff8a75]/[0.04] p-6 sm:p-7">
        <h2 className="text-lg font-semibold">Delete account</h2>
        <p className="mt-1 text-sm text-paper/55">Permanently removes your account and all saved progress. This can&apos;t be undone.</p>
        {confirmDelete ? (
          <form
            className="mt-5 flex flex-col gap-3 sm:flex-row"
            onSubmit={async (e) => {
              e.preventDefault();
              if (await remove.run(() => send("/api/auth/me", "DELETE", { password: deletePassword }), "Account deleted")) {
                router.replace("/");
                router.refresh();
              }
            }}
          >
            <input type="password" placeholder="Confirm with your password" value={deletePassword} onChange={(e) => setDeletePassword(e.target.value)} className={inputClass} autoComplete="current-password" aria-label="Password" autoFocus />
            <button disabled={!deletePassword || remove.busy} className="inline-flex shrink-0 items-center justify-center gap-2 rounded-xl bg-[#ff8a75] px-5 py-3 text-sm font-semibold text-ink disabled:opacity-40">
              {remove.busy && <Loader2 className="size-4 animate-spin" />} Delete forever
            </button>
            <button type="button" onClick={() => setConfirmDelete(false)} className="rounded-xl px-4 py-3 text-sm text-paper/60 hover:text-paper">Cancel</button>
          </form>
        ) : (
          <button onClick={() => setConfirmDelete(true)} className="mt-5 rounded-xl border border-[#ff8a75]/40 px-5 py-3 text-sm text-[#ffc2b8] hover:bg-[#ff8a75]/10">Delete my account</button>
        )}
        <div className="mt-3"><Feedback error={remove.error} ok={remove.ok} /></div>
      </section>
    </>
  );
}

function AiSettings() {
  const [url, setUrl] = useState(runtimeUrl);
  const [model, setModel] = useState<string>(browserModelChoice);
  const [voice, setVoice] = useState(() => localStorage.getItem("lumen.voice") !== "off");
  const [probe, setProbe] = useState<{ busy: boolean; text: string; ok?: boolean }>({ busy: false, text: "" });

  async function testRuntime() {
    setRuntimeUrl(url);
    setProbe({ busy: true, text: "" });
    const status = await probeDesktop(2500);
    setProbe(status.ok ? { busy: false, ok: true, text: `Connected · ${status.model} · ${status.voice || "browser"} voice` } : { busy: false, ok: false, text: "Not reachable. Start Lumen's runtime on this computer, then try again." });
  }

  return (
      <Card title="AI and voice" description="Live AI answers instantly with nothing to install. For full privacy, run a model on this device instead.">
      <div className="space-y-6">
        <div>
          <p className="text-sm font-medium">Desktop runtime address</p>
          <p className="mt-1 text-xs text-paper/50">The Lumen desktop app serves a local model and studio voices at this address.</p>
          <div className="mt-3 flex gap-2">
            <input value={url} onChange={(e) => setUrl(e.target.value)} className={inputClass} aria-label="Runtime address" spellCheck={false} />
            <button onClick={testRuntime} className="inline-flex shrink-0 items-center gap-2 rounded-xl bg-white/10 px-4 text-sm hover:bg-white/15">{probe.busy && <Loader2 className="size-4 animate-spin" />} Test</button>
          </div>
          {probe.text && <p className={`mt-2 text-sm ${probe.ok ? "text-[#9be3bd]" : "text-[#ffc2b8]"}`}>{probe.text}</p>}
        </div>
        <div>
          <p className="text-sm font-medium">On-device browser model</p>
          <div className="mt-3 grid gap-2 sm:grid-cols-2">
            {BROWSER_MODELS.map((m) => (
              <button key={m.id} onClick={() => { setModel(m.id); setBrowserModelChoice(m.id); }} className={`rounded-xl border p-4 text-left text-sm transition ${model === m.id ? "border-glow/50 bg-glow/[0.06]" : "border-line hover:border-white/20"}`}>
                <span className="block font-semibold">{m.label} <span className="font-normal text-mute">· {m.size}</span></span>
                <span className="mt-1 block text-xs text-paper/55">{m.note}</span>
              </button>
            ))}
          </div>
          <p className="mt-2 text-xs text-paper/45">A new choice applies the next time you open a world.</p>
        </div>
        <label className="flex cursor-pointer items-center justify-between gap-4">
          <span>
            <span className="block text-sm font-medium">Speak answers aloud</span>
            <span className="block text-xs text-paper/50">Guides read their replies in their own voice.</span>
          </span>
          <input type="checkbox" checked={voice} onChange={(e) => { setVoice(e.target.checked); localStorage.setItem("lumen.voice", e.target.checked ? "on" : "off"); }} className="peer sr-only" />
          <span className="relative h-7 w-12 shrink-0 rounded-full bg-white/15 transition peer-checked:bg-glow peer-focus-visible:outline-2 peer-focus-visible:outline-glow after:absolute after:left-1 after:top-1 after:size-5 after:rounded-full after:bg-paper after:transition peer-checked:after:translate-x-5" />
        </label>
      </div>
    </Card>
  );
}
