import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { worldBySlug } from "@/lib/content";
import { optionalAccount } from "@/lib/session-user";
import { WorldExperience } from "@/components/world/WorldExperience";

export async function generateMetadata({ params }: PageProps<"/world/[slug]">): Promise<Metadata> {
  const world = worldBySlug((await params).slug);
  return { title: world ? world.title : "World not found", description: world?.description };
}

export default async function WorldPage({ params }: PageProps<"/world/[slug]">) {
  const { slug } = await params;
  const world = worldBySlug(slug);
  if (!world) notFound();
  const account = await optionalAccount();
  const discovered = account?.progress.discoveries.filter((d) => d.world === world.id).map((d) => d.item) ?? [];
  return <WorldExperience slug={world.slug} visitorName={account?.user.name.split(" ")[0] ?? ""} signedIn={Boolean(account)} discovered={discovered} />;
}