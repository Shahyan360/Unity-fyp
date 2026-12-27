// Hosted conversation ("Live AI"): streams a reply from an open-weight model.
//
// Default: Gemma 4 through Google's Gemini API (set GEMINI_API_KEY). Gemma has no paid tier on
// that API, so these requests are free of charge and can never be billed; when Google's free
// quota is used up or the model is busy, the request fails and the visitor gets verified notes.
//
// Optional OpenAI-compatible hosts, tried after Gemma: LLM_BASE_URL + LLM_API_KEY (+ LLM_MODELS),
// or Vercel AI Gateway with AI_GATEWAY_API_KEY. Without a Gemini key the Gateway is used through
// the deployment's OIDC token, as before; with one, the Gateway is used only if configured.
import { getVercelOidcToken } from "@vercel/oidc";
import { GUIDES, worldById, type GuideId, type WorldId } from "@/lib/content";
import { systemPrompt, type Turn } from "@/lib/engine/knowledge";

export const runtime = "nodejs";
export const maxDuration = 30;

const list = (value: string) => value.split(",").map((m) => m.trim()).filter(Boolean);

const GEMINI_BASE = "https://generativelanguage.googleapis.com/v1beta";
const GEMINI_KEY = process.env.GEMINI_API_KEY || "";
// The 26B mixture-of-experts model starts answering in about 1-2 s. When busy it says so at once
// (503), so quick retries work well. The 31B model queues for 10-40 s when busy, so it is not in
// the default list; GEMINI_MODELS can add it.
const GEMINI_MODELS = GEMINI_KEY ? list(process.env.GEMINI_MODELS || "gemma-4-26b-a4b-it") : [];

const OPENAI_CONFIGURED = Boolean(process.env.LLM_BASE_URL || process.env.LLM_API_KEY || process.env.AI_GATEWAY_API_KEY);
const OPENAI_BASE = (process.env.LLM_BASE_URL || "https://ai-gateway.vercel.sh/v1").replace(/\/+$/, "");
const OPENAI_MODELS = OPENAI_CONFIGURED || !GEMINI_KEY
  ? list(process.env.LLM_MODELS || "google/gemma-4-31b-it,openai/gpt-oss-120b")
  : [];

type Provider = "gemini" | "openai";
const PROVIDERS: Provider[] = [...(GEMINI_MODELS.length ? ["gemini" as const] : []), ...(OPENAI_MODELS.length ? ["openai" as const] : [])];
const FIRST_MODEL = GEMINI_MODELS[0] ?? OPENAI_MODELS[0] ?? "";

async function openaiToken(): Promise<string | null> {
  if (process.env.LLM_API_KEY) return process.env.LLM_API_KEY;
  if (process.env.AI_GATEWAY_API_KEY) return process.env.AI_GATEWAY_API_KEY;
  try {
    return await getVercelOidcToken();
  } catch {
    return null;
  }
}

/** The provider's machine-readable error type ("authentication_error", "UNAVAILABLE", …), if it sent one. */
function errorType(body: string): string {
  try {
    const parsed = JSON.parse(body);
    const error = (Array.isArray(parsed) ? parsed[0] : parsed)?.error;
    const reason = Array.isArray(error?.details) ? error.details.find((d: { reason?: unknown }) => typeof d?.reason === "string")?.reason : undefined;
    const type = [reason, error?.type, error?.code, error?.status].find((v) => typeof v === "string") ?? "";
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
 * Account-level refusals (an invalid key, no access, no credit, an unverified account) affect
 * every model of a provider, so they are remembered for a few minutes per server instance. The
 * status check then reports Live AI as unavailable and visitors start in Knowledge mode instead
 * of failing over on every question. A busy model or a used-up quota is not a refusal.
 */
const REFUSAL_MS = 5 * 60_000;
const refusal = (status: number, type = "") => status === 401 || status === 402 || status === 403 || (status === 400 && /API_KEY/i.test(type));
const refused = new Map<Provider, { until: number; type: string }>();
const checkedAt = new Map<Provider, number>();
const isRefused = (p: Provider) => (refused.get(p)?.until ?? 0) > Date.now();
function refuse(p: Provider, type: string) {
  refused.set(p, { until: Date.now() + REFUSAL_MS, type });
}

/** Whether a provider accepts this site's credentials: checked at most every few minutes per instance. */
async function reachable(p: Provider): Promise<boolean> {
  if (isRefused(p)) return false;
  if (Date.now() - (checkedAt.get(p) ?? 0) < REFUSAL_MS) return true;
  checkedAt.set(p, Date.now());
  try {
    let response: Response;
    if (p === "gemini") {
      // Reading the model's description checks the key without using any generation quota.
      response = await fetch(`${GEMINI_BASE}/models/${GEMINI_MODELS[0]}`, { headers: { "x-goog-api-key": GEMINI_KEY }, signal: AbortSignal.timeout(6000) });
    } else {
      const token = await openaiToken();
      if (!token) {
        refuse(p, "not_configured");
        return false;
      }
      response = await fetch(`${OPENAI_BASE}/chat/completions`, {
        method: "POST",
        headers: { Authorization: `Bearer ${token}`, "Content-Type": "application/json" },
        body: JSON.stringify({ model: OPENAI_MODELS[0], messages: [{ role: "user", content: "Hi" }], max_tokens: 1 }),
        signal: AbortSignal.timeout(6000),
      });
    }
    if (!response.ok) {
      const type = errorType(await response.text());
      if (refusal(response.status, type)) {
        refuse(p, type);
        return false;
      }
    } else {
      await response.body?.cancel();
    }
  } catch {
    // Slow or unreachable is not a refusal; each question still falls back if needed.
  }
  return true;
}

export async function GET() {
  const results = await Promise.all(PROVIDERS.map(reachable));
  const ok = results.some(Boolean);
  const reason = PROVIDERS.length ? refused.get(PROVIDERS[0])?.type || "refused" : "not_configured";
  return Response.json({ ok, model: FIRST_MODEL, ...(ok ? {} : { reason }) }, { headers: { "Cache-Control": "no-store" } });
}

interface Body {
  world?: string;
  guide?: string;
  query?: string;
  history?: Turn[];
  focus?: string;
  visitorName?: string;
}

interface Attempt {
  provider: Provider;
  model: string;
}

/** Gemini wants alternating user/model turns that start with the user. */
function geminiContents(turns: { role: string; content: string }[]) {
  const contents: { role: "user" | "model"; parts: { text: string }[] }[] = [];
  for (const turn of turns) {
    const role = turn.role === "assistant" ? "model" : "user";
    if (!contents.length && role === "model") continue;
    const last = contents[contents.length - 1];
    if (last?.role === role) last.parts[0].text += `\n\n${turn.content}`;
    else contents.push({ role, parts: [{ text: turn.content }] });
  }
  return contents;
}

async function open(attempt: Attempt, system: string, turns: { role: string; content: string }[], signal: AbortSignal): Promise<Response> {
  if (attempt.provider === "gemini") {
    return fetch(`${GEMINI_BASE}/models/${attempt.model}:streamGenerateContent?alt=sse`, {
      method: "POST",
      headers: { "x-goog-api-key": GEMINI_KEY, "Content-Type": "application/json" },
      body: JSON.stringify({
        systemInstruction: { parts: [{ text: system }] },
        contents: geminiContents(turns),
        // Gemma 4 always thinks a little; "minimal" keeps the first words to a second or two.
        // Thought parts are flagged and never shown. The limit leaves room for that thinking.
        generationConfig: { temperature: 0.4, topP: 0.9, maxOutputTokens: 1024, thinkingConfig: { thinkingLevel: "minimal" } },
      }),
      signal,
    });
  }
  const token = await openaiToken();
  return fetch(`${OPENAI_BASE}/chat/completions`, {
    method: "POST",
    headers: { Authorization: `Bearer ${token ?? ""}`, "Content-Type": "application/json" },
    body: JSON.stringify({
      model: attempt.model, messages: [{ role: "system", content: system }, ...turns], stream: true, temperature: 0.4, top_p: 0.9, max_tokens: 220,
      ...(attempt.model.includes("gpt-oss") ? { reasoning_effort: "low" } : {}),
    }),
    signal,
  });
}

/** The visible text in one server-sent event, skipping Gemini's thought parts. */
function eventText(provider: Provider, data: string): string {
  const event = JSON.parse(data);
  if (provider === "openai") return event.choices?.[0]?.delta?.content ?? "";
  let text = "";
  for (const part of event.candidates?.[0]?.content?.parts ?? []) if (!part.thought && typeof part.text === "string") text += part.text;
  return text;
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

  const attempts: Attempt[] = [
    ...GEMINI_MODELS.map((model) => ({ provider: "gemini" as const, model })),
    ...OPENAI_MODELS.map((model) => ({ provider: "openai" as const, model })),
  ].filter((a) => !isRefused(a.provider));
  if (!PROVIDERS.length) return Response.json({ error: "The hosted model isn't configured." }, { status: 503 });
  if (!attempts.length) return Response.json({ error: "Live AI isn't available on this site right now." }, { status: 503 });

  const history = (Array.isArray(body.history) ? body.history : [])
    .filter((t) => (t?.role === "user" || t?.role === "assistant") && typeof t.content === "string")
    .slice(-8)
    .map((t) => ({ role: t.role, content: t.content.slice(0, 800) }));
  const turns = [...history, { role: "user", content: query }];
  const previous = [...history].reverse().find((t) => t.role === "user")?.content;
  const system = systemPrompt(world.id as WorldId, guide, query, { visitorName: body.visitorName?.slice(0, 40), focus: body.focus?.slice(0, 120), previous });

  // Try each model until one starts streaming. The free Gemma model is often briefly overloaded:
  // it answers 503 within half a second, and a retry a moment later usually gets through (9 of 10
  // questions within six tries in testing). So busy failures get further passes after a short
  // pause, until a deadline; after that the visitor gets verified notes. A used-up quota (429)
  // gets one retry. Only the wait for a model to start answering is timed; a reply that has
  // started streams to the end. Failures are summarised for the response (HTTP status and the
  // provider's error type only, never message text or credentials).
  const started = Date.now();
  const deadline = started + 10_000;
  let upstream: Response | null = null;
  let used: Attempt | null = null;
  const failures: { model: string; status: number; type: string }[] = [];
  for (let pass = 0; pass < 10 && !upstream; pass++) {
    if (pass > 0) {
      const last = failures.slice(-attempts.length);
      const busy = last.some((f) => f.status === 503 || f.status === 500 || f.status === 0) || (pass === 1 && last.some((f) => f.status === 429));
      if (!busy || Date.now() + 1500 > deadline) break;
      await new Promise((r) => setTimeout(r, 600));
    }
    for (const attempt of attempts) {
      if (isRefused(attempt.provider)) continue;
      // A free Gemma request that is going to work starts within about 1.5 s.
      const wait = Math.min(attempt.provider === "gemini" ? 5_000 : 20_000, deadline - Date.now());
      if (wait < 1000) break;
      const waiting = new AbortController();
      const timer = setTimeout(() => waiting.abort(new DOMException("No answer started in time.", "TimeoutError")), wait);
      try {
        const response = await open(attempt, system, turns, AbortSignal.any([request.signal, waiting.signal]));
        clearTimeout(timer);
        if (response.ok && response.body) {
          upstream = response;
          used = attempt;
          break;
        }
        const detail = (await response.text()).slice(0, 400);
        const type = errorType(detail);
        console.warn(`[chat] ${attempt.model} answered ${response.status} ${type}`);
        failures.push({ model: attempt.model, status: response.status, type });
        if (refusal(response.status, type)) refuse(attempt.provider, type);
      } catch (error) {
        clearTimeout(timer);
        if (request.signal.aborted) return new Response(null, { status: 499 });
        console.warn(`[chat] ${attempt.model} failed: ${(error as Error).name}`);
        failures.push({ model: attempt.model, status: 0, type: (error as Error).name === "TimeoutError" ? "timeout" : "network" });
      }
    }
  }
  if (!upstream?.body || !used) {
    if (failures.length && failures.every((f) => refusal(f.status, f.type))) {
      return Response.json({ error: "Live AI isn't available on this site right now.", failures }, { status: 503 });
    }
    return Response.json({ error: "Live AI is busy right now, so this answer comes from verified notes.", failures }, { status: 502 });
  }
  refused.delete(used.provider);
  const provider = used.provider;

  // Re-emit the provider's server-sent events as plain text deltas.
  const reader = upstream.body.getReader();
  const decoder = new TextDecoder();
  const encoder = new TextEncoder();
  const stream = new ReadableStream<Uint8Array>({
    async pull(controller) {
      let pending = "";
      const emit = (line: string) => {
        const data = line.startsWith("data:") ? line.slice(5).trim() : "";
        if (!data || data === "[DONE]") return;
        try {
          const text = eventText(provider, data);
          if (text) controller.enqueue(encoder.encode(text));
        } catch {}
      };
      for (;;) {
        const { value, done } = await reader.read();
        if (done) break;
        pending += decoder.decode(value, { stream: true });
        const lines = pending.split("\n");
        pending = lines.pop() ?? "";
        lines.forEach(emit);
      }
      emit(pending + decoder.decode());
      controller.close();
    },
    cancel() {
      void reader.cancel();
    },
  });
  return new Response(stream, {
    headers: { "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store", "X-Lumen-Model": used.model },
  });
}
