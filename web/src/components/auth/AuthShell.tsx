import Image from "next/image";
import { Logo } from "@/components/Brand";
import { GUIDES } from "@/lib/content";

export function AuthShell({ children, image = "/media/scene-forum.webp", quote }: { children: React.ReactNode; image?: string; quote: { guide: keyof typeof GUIDES; text: string } }) {
  const guide = GUIDES[quote.guide];
  return (
    <div className="grid min-h-svh lg:grid-cols-[1.05fr_1fr]">
      <aside className="relative hidden overflow-hidden lg:block">
        <Image src={image} alt="" fill priority sizes="50vw" className="kenburns object-cover" />
        <div className="absolute inset-0 bg-gradient-to-t from-ink via-ink/40 to-ink/20" />
        <div className="absolute inset-0 bg-gradient-to-r from-transparent to-ink" />
        <div className="absolute left-10 top-8"><Logo /></div>
        <figure className="absolute inset-x-10 bottom-12 max-w-lg">
          <blockquote className="display text-3xl font-light leading-snug text-paper">“{quote.text}”</blockquote>
          <figcaption className="mt-6 flex items-center gap-3">
            <span className="relative size-12 overflow-hidden rounded-full ring-2 ring-white/20">
              <Image src={guide.portrait} alt="" fill sizes="48px" className="scale-150 object-cover object-[50%_28%]" />
            </span>
            <span>
              <span className="block font-semibold">{guide.name}</span>
              <span className="block text-sm text-paper/60">{guide.role}</span>
            </span>
          </figcaption>
        </figure>
      </aside>
      <main className="relative flex items-center justify-center px-6 py-16">
        <div className="absolute right-0 top-0 -z-10 size-[420px] rounded-full bg-glow/10 blur-[120px]" />
        <div className="absolute left-6 top-6 lg:hidden"><Logo /></div>
        {children}
      </main>
    </div>
  );
}
