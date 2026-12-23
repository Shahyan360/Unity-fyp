import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { AuthForm } from "@/components/auth/AuthForm";
import { AuthShell } from "@/components/auth/AuthShell";
import { currentUser } from "@/lib/auth";
import { StoreUnavailableError } from "@/lib/db";

export const metadata: Metadata = { title: "Sign in" };

export default async function LoginPage() {
  try {
    if (await currentUser()) redirect("/app");
  } catch (error) {
    if (!(error instanceof StoreUnavailableError)) throw error;
  }
  return (
    <AuthShell quote={{ guide: "orion", text: "Every object here opens a question about the people who made it. Welcome back." }} image="/media/scene-museum.webp">
      <Suspense>
        <AuthForm mode="login" />
      </Suspense>
    </AuthShell>
  );
}
