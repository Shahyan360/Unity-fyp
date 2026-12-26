// Hosted conversation: streams a reply from an open-weight model through the
// Vercel AI Gateway. On Vercel the function authenticates with its own OIDC
// token, so no API key is stored anywhere. LLM_BASE_URL / LLM_API_KEY /
// LLM_MODELS can point it at any other OpenAI-compatible host instead.
import { getVercelOidcToken } from "@vercel/oidc";
import { GUIDES, worldById, type GuideId, type WorldId } from "@/lib/content";
import { systemPrompt, type Turn } from "@/lib/engine/knowledge";

export const runtime = "nodejs";
export const maxDuration = 30;

const BASE = (process.env.LLM_BASE_URL || "https://ai-gateway.vercel.sh/v1").replace(/\/+$/, "");
const MODELS = (process.env.LLM_MODELS || "google/gemma-4-31b-it,openai/gpt-oss-120b").split(",").map((m) => m.trim()).filter(Boolean);

async function credential(): Promise<string | null> {
  if (process.env.LLM_API_KEY) return process.env.LLM_API_KEY;
  if (process.env.AI_GATEWAY_API_KEY) return process.env.AI_GATEWAY_API_KEY;
  try {
    return await getVercelOidcToken();
  } catch {
    return null;
  }
}

/** The provider's machine-readable error type ("authentication_error", …), if it sent one. */
function errorType(body: string): string {
  try {
    const error = JSON.parse(body)?.error;
    const type = typeof error?.type === "string" ? error.type : typeof error?.code === "string" ? error.code : "";
    return /^[a-z0-9_.-]{1,60}$/i.test(type) ? type : "unknown";
  } catch {
    return "unknown";
  }
}

/* Best-effort abuse guard per server instance: a burst limit per visitor. */
const hits = new Map<string, number[]>();
function limited(ip: string) {
  const now = Date.now();
  const recent = (hits.get(ip) ?? []).filter((t) => now - t < 60_000);
  recent.push(now);
  hits.set(ip, recent);
  if (hits.size > 5000) hits.clear();
  return recent.length > 20;
}

/*
 * Account-level refusals (401/402/403: no access, no credit, account not verified) affect every
 * model, so they are remembered for a few minutes per server instance. The status check then says
 * Live AI is unavailable and visitors start in Knowledge mode instead of failing over on every
 * question. Rate limits, timeouts and provider errors are not refusals: Live AI stays on for those.
 */
const REFUSAL_MS = 5 * 60_000;
const refusal = (status: number) => status === 401 || status === 402 || status === 403;
let refusedUntil = 0;
let refusedType = "";
let checkedAt = 0;

/** A one-token request to the first model, at most every few minutes per instance. */
async function reachable(token: string): Promise<boolean> {
  if (Date.now() < refusedUntil) return false;
  if (Date.now() - checkedAt < REFUSAL_MS) return true;
  checkedAt = Date.now();
  try {
    const response = await fetch(`${BASE}/chat/completions`, {
      method: "POST",
      headers: { Authorization: `Bearer ${token}`, "Content-Type": "application/json" },
      body: JSON.stringify({ model: MODELS[0], messages: [{ role: "user", content: "Hi" }], max_tokens: 1 }),
      signal: AbortSignal.timeout(6000),
    });
    if (refusal(response.status)) {
      refusedUntil = Date.now() + REFUSAL_MS;
      refusedType = errorType(await response.text());
      return false;
    }
    await response.body?.cancel();
  } catch {
    // Slow or unreachable is not a refusal; each question still falls back if needed.
  }
  return true;
}

export async function GET() {
  const token = await credential();
  const ok = token ? await reachable(token) : false;
  return Response.json(
    { ok, model: MODELS[0], ...(ok ? {} : { reason: token ? refusedType || "refused" : "not_configured" }) },
    { headers: { "Cache-Control": "no-store" } },
  );
}

interface Body {
  world?: string;
  guide?: string;
  query?: string;
  history?: Turn[];
  focus?: string;
  visitorName?: string;
}

export async function POST(request: Request) {
  const ip = request.headers.get("x-forwarded-for")?.split(",")[0]?.trim() || "local";
  if (limited(ip)) return Response.json({ error: "Too many questions at once — give it a few seconds." }, { status: 429 });

  let body: Body;
  try {
    body = await request.json();
  } catch {
    return Response.json({ error: "Bad request." }, { status: 400 });
  }
  const world = worldById(body.world ?? "");
  const guide = body.guide && body.guide in GUIDES ? (body.guide as GuideId) : null;
  const query = (body.query ?? "").toString().trim().slice(0, 600);
  if (!world || !guide || !query) return Response.json({ error: "Bad request." }, { status: 400 });

  const token = await credential();
  if (!token) return Response.json({ error: "The hosted model isn't configured." }, { status: 503 });

  const history = (Array.isArray(body.history) ? body.history : [])
    .filter((t) => (t?.role === "user" || t?.role === "assistant") && typeof t.content === "string")
    .slice(-8)
    .map((t) => ({ role: t.role, content: t.content.slice(0, 800) }));
  const messages = [
    { role: "system", content: systemPrompt(world.id as WorldId, guide, query, { visitorName: body.visitorName?.slice(0, 40), focus: body.focus?.slice(0, 120) }) },
    ...history,
    { role: "user", content: query },
  ];

  // Try each model until one starts streaming. Failures are summarised for the response (HTTP
  // status and the provider's error type only, never message text or credentials) so an
  // operator can tell a missing model from an authorisation or billing refusal without logs.
  let upstream: Response | null = null;
  let used = "";
  const failures: { model: string; status: number; type: string }[] = [];
  for (const model of MODELS) {
    try {
      const response = await fetch(`${BASE}/chat/completions`, {
        method: "POST",
        headers: { Authorization: `Bearer ${token}`, "Content-Type": "application/json" },
        body: JSON.stringify({
          model, messages, stream: true, temperature: 0.4, top_p: 0.9, max_tokens: 220,
          ...(model.includes("gpt-oss") ? { reasoning_effort: "low" } : {}),
        }),
        signal: AbortSignal.any([request.signal, AbortSignal.timeout(20_000)]),
      });
      if (response.ok && response.body) {
        upstream = response;
        used = model;
        break;
      }
      const detail = (await response.text()).slice(0, 300);
      console.warn(`[chat] ${model} answered ${response.status}: ${detail}`);
      failures.push({ model, status: response.status, type: errorType(detail) });
    } catch (error) {
      if (request.signal.aborted) return new Response(null, { status: 499 });
      console.warn(`[chat] ${model} failed: ${(error as Error).message}`);
      failures.push({ model, status: 0, type: (error as Error).name === "TimeoutError" ? "timeout" : "network" });
    }
  }
  if (!upstream?.body) {
    if (failures.length && failures.every((f) => refusal(f.status))) {
      refusedUntil = Date.now() + REFUSAL_MS;
      refusedType = failures[0].type;
      return Response.json({ error: "Live AI isn't available on this site right now.", failures }, { status: 503 });
    }
    return Response.json({ error: "The hosted model is unavailable right now.", failures }, { status: 502 });
  }
  refusedUntil = 0;

  // Re-emit the OpenAI SSE stream as plain text deltas.
  const reader = upstream.body.getReader();
  const decoder = new TextDecoder();
  const encoder = new TextEncoder();
  const stream = new ReadableStream<Uint8Array>({
    async pull(controller) {
      let pending = "";
      for (;;) {
        const { value, done } = await reader.read();
        if (done) break;
        pending += decoder.decode(value, { stream: true });
        const lines = pending.split("\n");
        pending = lines.pop() ?? "";
        for (const line of lines) {
          const data = line.startsWith("data:") ? line.slice(5).trim() : "";
          if (!data || data === "[DONE]") continue;
          try {
            const token = JSON.parse(data).choices?.[0]?.delta?.content;
            if (token) controller.enqueue(encoder.encode(token));
          } catch {}
        }
      }
      controller.close();
    },
    cancel() {
      void reader.cancel();
    },
  });
  return new Response(stream, {
    headers: { "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store", "X-Lumen-Model": used },
  });
}
