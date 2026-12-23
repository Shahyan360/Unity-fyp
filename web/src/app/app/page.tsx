import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { ArrowRight, Compass, Flame, MessageCircle, Sparkles } from "lucide-react";
import { requireAccount } from "@/lib/session-user";
import { GUIDES, HUB, WORLDS, worldById } from "@/lib/content";
import { Greeting, RuntimeCard } from "@/components/app/DashboardClient";

export const metadata: Metadata = { title: "Your worlds" };

export default async function Dashboard() {
  const account = await requireAccount();
  if (account.kind !== "signed-in") return null;
  const { user, progress } = account;
  const last = worldById(progress.last_world);
  const resume = last && last.id !== "general_assistant" ? last : null;
  const firstName = user.name.split(" ")[0];
  const visitedCount = WORLDS.filter((w) => progress.worlds_visited.includes(w.id)).length;

  const stats = [
    { icon: Compass, label: "Worlds explored", value: `${visitedCount}/${WORLDS.length}` },
    { icon: MessageCircle, label: "Conversations", value: progress.total_conversations },
    { icon: Sparkles, label: "Discoveries", value: progress.discovery_count },
    { icon: Flame, label: "Day streak", value: progress.streak_days },
  ];

  return (
    <main className="relative isolate pb-24">
      <div className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[520px] overflow-hidden">
        <Image src={resume?.scene ?? "/media/scene-forum.webp"} alt="" fill priority sizes="100vw" className="object-cover opacity-25" />
        <div className="absolute inset-0 bg-gradient-to-b from-ink/40 via-ink/80 to-ink" />
      </div>

      <section className="mx-auto max-w-7xl px-6 pt-14">
        <Greeting name={firstName} />
        <p className="mt-3 max-w-2xl text-paper/65">
          {progress.total_conversations === 0
            ? "Pick a world below and say hello. Your guides remember where you've been, and every discovery is saved to your account."
            : `You've had ${progress.total_conversations} conversation${progress.total_conversations === 1 ? "" : "s"} across ${progress.worlds_visited.length} world${progress.worlds_visited.length === 1 ? "" : "s"}. Ready for more?`}
        </p>

        <div className="mt-10 grid gap-4 lg:grid-cols-[1.4fr_1fr]">
          {resume ? (
            <Link href={`/app/world/${resume.slug}`} className="group relative isolate overflow-hidden rounded-3xl border border-line p-7 transition hover:border-white/20">
              <Image src={resume.image} alt="" fill sizes="(max-width: 1024px) 100vw, 60vw" className="-z-10 object-cover opacity-60 transition duration-700 group-hover:scale-105" />
              <div className="absolute inset-0 -z-10 bg-gradient-to-r from-ink via-ink/75 to-transparent" />
              <p className="text-xs font-semibold uppercase tracking-[0.2em]" style={{ color: resume.accent }}>Continue exploring</p>
              <h2 className="display mt-3 text-4xl font-light">{resume.title}</h2>
              <p className="mt-2 max-w-sm text-paper/70">{resume.tagline}</p>
              <span className="mt-8 inline-flex items-center gap-2 rounded-full bg-paper px-5 py-2.5 text-sm font-semibold text-ink">
                Return with {resume.guides.map((g) => GUIDES[g].name.replace("Professor ", "")).join(" & ")} <ArrowRight className="size-4 transition group-hover:translate-x-1" />
              </span>
            </Link>
          ) : (
            <Link href={`/app/world/${HUB.slug}`} className="group relative isolate overflow-hidden rounded-3xl border border-line p-7 transition hover:border-white/20">
              <div className="absolute inset-0 -z-10 bg-[radial-gradient(circle_at_85%_30%,rgba(242,194,107,0.22),transparent_55%)]" />
              <div className="flex items-center gap-5">
                <div className="relative size-20 shrink-0 overflow-hidden rounded-2xl border border-white/10">
                  <Image src={GUIDES.kai.portrait} alt="Kai" fill sizes="80px" className="object-cover" />
                </div>
                <div>
                  <p className="text-xs font-semibold uppercase tracking-[0.2em] text-glow">Start here</p>
                  <h2 className="display mt-1 text-3xl font-light">Meet Kai in the Courtyard</h2>
                </div>
              </div>
              <p className="mt-5 max-w-md text-paper/70">Not sure where to begin? Kai can suggest a world, answer anything, and help you find your feet.</p>
              <span className="mt-7 inline-flex items-center gap-2 rounded-full bg-paper px-5 py-2.5 text-sm font-semibold text-ink">
                Say hello <ArrowRight className="size-4 transition group-hover:translate-x-1" />
              </span>
            </Link>
          )}
          <RuntimeCard />
        </div>

        <div className="mt-4 grid grid-cols-2 gap-4 md:grid-cols-4">
          {stats.map(({ icon: Icon, label, value }) => (
            <div key={label} className="glass rounded-2xl p-5">
              <Icon className="size-4 text-glow" />
              <p className="mt-4 text-3xl font-semibold tabular-nums">{value}</p>
              <p className="mt-1 text-sm text-mute">{label}</p>
            </div>
          ))}
        </div>
      </section>

      <section className="mx-auto mt-16 max-w-7xl px-6">
        <div className="flex items-end justify-between">
          <h2 className="display text-3xl font-light">Worlds</h2>
          <Link href={`/app/world/${HUB.slug}`} className="text-sm text-paper/60 hover:text-paper">Ask Kai where to go →</Link>
        </div>
        <div className="mt-6 grid gap-5 sm:grid-cols-2">
          {WORLDS.map((world) => {
            const visited = progress.worlds_visited.includes(world.id);
            const found = progress.discoveries.filter((d) => d.world === world.id).length;
            return (
              <Link key={world.id} href={`/app/world/${world.slug}`} className="group relative isolate flex min-h-[300px] flex-col justify-end overflow-hidden rounded-3xl border border-line p-6 transition hover:-translate-y-0.5 hover:border-white/20">
                <Image src={world.image} alt="" fill sizes="(max-width: 640px) 100vw, 50vw" className="-z-10 object-cover transition duration-700 group-hover:scale-105" />
                <div className="absolute inset-0 -z-10 bg-gradient-to-t from-ink via-ink/60 to-transparent" />
                <div className="absolute right-5 top-5 flex -space-x-2">
                  {world.guides.map((g) => (
                    <span key={g} className="relative size-10 overflow-hidden rounded-full border-2 border-ink">
                      <Image src={GUIDES[g].portrait} alt={GUIDES[g].name} fill sizes="40px" className="object-cover" />
                    </span>
                  ))}
                </div>
                <p className="text-xs font-semibold uppercase tracking-[0.2em]" style={{ color: world.accent }}>{world.kicker}</p>
                <h3 className="display mt-2 text-3xl font-light">{world.title}</h3>
                <p className="mt-1.5 max-w-md text-sm text-paper/70">{world.tagline}</p>
                <div className="mt-5 flex items-center gap-3 text-xs text-paper/60">
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-black/40 px-3 py-1.5 backdrop-blur">
                    <span className="size-1.5 rounded-full" style={{ background: visited ? world.accent : "rgb(255 255 255 / 0.3)" }} />
                    {visited ? "Visited" : "New"}
                  </span>
                  <span className="rounded-full bg-black/40 px-3 py-1.5 backdrop-blur">{found}/{world.exhibits.length} {world.exhibitLabel.toLowerCase()} explored</span>
                  <span className="rounded-full bg-black/40 px-3 py-1.5 backdrop-blur">{progress.conversations[world.id] ?? 0} chats</span>
                </div>
              </Link>
            );
          })}
        </div>
      </section>

      <section className="mx-auto mt-16 max-w-7xl px-6">
        <h2 className="display text-3xl font-light">Recent discoveries</h2>
        {progress.discoveries.length ? (
          <ul className="mt-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {progress.discoveries.slice(-9).reverse().map((d) => {
              const w = worldById(d.world);
              return (
                <li key={d.world + d.item} className="glass flex items-center gap-4 rounded-2xl p-4">
                  <span className="grid size-10 shrink-0 place-items-center rounded-xl" style={{ background: `${w?.accent ?? "#f2c26b"}22`, color: w?.accent }}>
                    <Sparkles className="size-4" />
                  </span>
                  <div className="min-w-0">
                    <p className="truncate font-medium">{d.item}</p>
                    <p className="text-xs text-mute">{w?.title} · {new Date(d.at).toLocaleDateString("en-GB", { day: "numeric", month: "short" })}</p>
                  </div>
                </li>
              );
            })}
          </ul>
        ) : (
          <p className="mt-4 text-paper/55">Ask a guide about an exhibit or landmark and it will appear here.</p>
        )}
      </section>
    </main>
  );
}
