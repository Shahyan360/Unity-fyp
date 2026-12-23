import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { AuthForm } from "@/components/auth/AuthForm";
import { AuthShell } from "@/components/auth/AuthShell";
import { currentUser } from "@/lib/auth";
import { StoreUnavailableError } from "@/lib/db";

export const metadata: Metadata = { title: "Create your account" };

export default async function SignupPage() {
  try {
    if (await currentUser()) redirect("/app");
  } catch (error) {
    if (!(error instanceof StoreUnavailableError)) throw error;
  }
  return (
    <AuthShell quote={{ guide: "aurelius", text: "Salve! The Forum is busy today — bread, oil and gossip. Come and see for yourself." }}>
      <Suspense>
        <AuthForm mode="signup" />
      </Suspense>
    </AuthShell>
  );
}
