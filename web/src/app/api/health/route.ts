import { json } from "@/lib/api";

export function GET() {
  const database = Boolean(process.env.DATABASE_URL || process.env.POSTGRES_URL || process.env.NEON_DATABASE_URL);
  return json({ status: "ok", service: "lumen-web", accounts: database ? "postgres" : process.env.VERCEL ? "not-configured" : "local-file" });
}
