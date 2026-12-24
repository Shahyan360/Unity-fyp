import type { Metadata, Viewport } from "next";
import { Fraunces, Inter } from "next/font/google";
import "./globals.css";

const inter = Inter({ variable: "--font-inter", subsets: ["latin"], display: "swap" });
const fraunces = Fraunces({ variable: "--font-fraunces", subsets: ["latin"], display: "swap", axes: ["opsz", "SOFT"] });

export const metadata: Metadata = {
  metadataBase: new URL(process.env.NEXT_PUBLIC_SITE_URL || "https://lumen-embodied-ai.vercel.app"),
  title: { default: "Lumen — Learn by talking to the world", template: "%s · Lumen" },
  description:
    "Lumen is an embodied AI learning experience. Walk ancient Rome, explore a museum, learn science and practise conversation with AI guides that run privately on your own device.",
  applicationName: "Lumen",
  openGraph: {
    title: "Lumen — Learn by talking to the world",
    description: "Embodied AI guides for history, science, culture and conversation. Step into living worlds and talk to AI guides — right in your browser, nothing to install.",
    images: [{ url: "/media/og.jpg", width: 1200, height: 630, alt: "Lumen — Step inside history. Ask it anything." }],
    type: "website",
  },
  twitter: { card: "summary_large_image" },
};

export const viewport: Viewport = {
  themeColor: "#07090c",
  colorScheme: "dark",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" className={`${inter.variable} ${fraunces.variable} h-full`}>
      <body className="grain min-h-full bg-ink text-paper">{children}</body>
    </html>
  );
}
