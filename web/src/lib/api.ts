import "server-only";
import { NextResponse } from "next/server";
import { StoreUnavailableError } from "./db";

export const json = (body: unknown, status = 200) =>
  NextResponse.json(body, { status, headers: { "Cache-Control": "no-store" } });

export const fail = (message: string, status: number) => json({ error: message }, status);

export async function body(request: Request): Promise<Record<string, unknown>> {
  try {
    const value = await request.json();
    return value && typeof value === "object" && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
  } catch {
    return {};
  }
}

export function clientKey(request: Request, suffix: string) {
  const ip = request.headers.get("x-forwarded-for")?.split(",")[0]?.trim() || "local";
  return `${ip}|${suffix}`;
}

/** Wrap a handler so a missing database gives one clear, honest message. */
export function handle<A extends unknown[]>(fn: (...args: A) => Promise<Response>) {
  return async (...args: A): Promise<Response> => {
    try {
      return await fn(...args);
    } catch (error) {
      if (error instanceof StoreUnavailableError) return fail(error.message, 503);
      console.error("Lumen API error", error);
      return fail("Something went wrong on our side. Please try again in a moment.", 500);
    }
  };
}
