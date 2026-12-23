// Copies the desktop backend's verified knowledge notes into the web app so both
// products ground answers in the same facts. Run: npm run sync-knowledge
import { readFileSync, writeFileSync, existsSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const source = join(here, "..", "..", "embodied-ai-backend", "data", "knowledge");
const target = join(here, "..", "src", "data", "knowledge.json");
if (!existsSync(source)) {
  console.log("Backend knowledge folder not found; keeping the committed copy.");
  process.exit(0);
}
const files = { general_assistant: "general.txt", ancient_rome: "history.txt", classroom: "academic.txt", cafe: "cafe.txt", museum: "museum.txt" };
const knowledge = {};
for (const [world, file] of Object.entries(files)) {
  knowledge[world] = readFileSync(join(source, file), "utf8").replace(/^\uFEFF/, "").split(/\r?\n/).map((l) => l.trim()).filter(Boolean);
}
writeFileSync(target, JSON.stringify(knowledge, null, 1) + "\n");
console.log("Synced", Object.values(knowledge).flat().length, "knowledge notes");
