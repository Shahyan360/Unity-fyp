import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { worldBySlug } from "@/lib/content";
import { requireAccount } from "@/lib/session-user";
import { WorldExperience } from "@/components/world/WorldExperience";

export async function generateMetadata({ params }: PageProps<"/app/world/[slug]">): Promise<Metadata> {
  const world = worldBySlug((await params).slug);
  return { title: world ? world.title : "World not found" };
}

export default async function WorldPage({ params }: PageProps<"/app/world/[slug]">) {
  const { slug } = await params;
  const world = worldBySlug(slug);
  if (!world) notFound();
  const account = await requireAccount(`/app/world/${slug}`);
  if (account.kind !== "signed-in") return null;
  const discovered = account.progress.discoveries.filter((d) => d.world === world.id).map((d) => d.item);
  return <WorldExperience slug={world.slug} visitorName={account.user.name.split(" ")[0]} discovered={discovered} />;
}
