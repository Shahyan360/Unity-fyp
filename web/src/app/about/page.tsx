import { SiteNav } from "@/components/landing/SiteNav";
import { DesktopCta, Guides, Hero, HowItWorks, Private, Worlds } from "@/components/landing/Sections";
import { Footer } from "@/components/landing/Footer";

export const metadata = { title: "About" };

export default function About() {
  return (
    <>
      <SiteNav />
      <main>
        <Hero />
        <Worlds />
        <Guides />
        <HowItWorks />
        <Private />
        <DesktopCta />
      </main>
      <Footer />
    </>
  );
}
