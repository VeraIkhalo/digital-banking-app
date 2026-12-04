"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { ApiError } from "@/lib/client-api";
import { Alert, Button, Card, Field, Input } from "./ui";

export function AuthForm({ mode, notice }: { mode: "login" | "register"; notice?: string }) {
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const isRegister = mode === "register";

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);
    setPending(true);
    const form = Object.fromEntries(new FormData(e.currentTarget));
    try {
      const res = await fetch(`/api/session${isRegister ? "?register" : ""}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(form),
      });
      const body = await res.json().catch(() => null);
      if (!res.ok) throw new ApiError(res.status, body);
      router.replace(body.user.role === "Admin" ? "/admin" : "/dashboard");
      router.refresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not reach the server.");
      setPending(false);
    }
  }

  return (
    <main className="flex min-h-screen items-center justify-center px-4">
      <div className="w-full max-w-sm space-y-6">
        <div className="text-center">
          <p className="text-2xl font-bold text-emerald-800">Mini Digital Bank</p>
          <p className="text-sm text-slate-500">{isRegister ? "Open your account in a minute" : "Sign in to continue"}</p>
        </div>
        <Card>
          <form onSubmit={onSubmit} className="space-y-4">
            {notice && <Alert kind="warning">{notice}</Alert>}
            {error && <Alert>{error}</Alert>}
            {isRegister && (
              <Field label="Full name">
                <Input name="fullName" required maxLength={100} autoComplete="name" />
              </Field>
            )}
            <Field label="Email">
              <Input name="email" type="email" required autoComplete="email" />
            </Field>
            <Field label="Password" hint={isRegister ? "At least 8 characters, with upper, lower case and a digit." : undefined}>
              <Input
                name="password"
                type="password"
                required
                minLength={isRegister ? 8 : undefined}
                autoComplete={isRegister ? "new-password" : "current-password"}
              />
            </Field>
            <Button type="submit" disabled={pending} className="w-full">
              {pending ? "Please wait…" : isRegister ? "Create account" : "Sign in"}
            </Button>
          </form>
        </Card>
        <p className="text-center text-sm text-slate-600">
          {isRegister ? "Already have an account? " : "New here? "}
          <Link className="font-medium text-emerald-700 hover:underline" href={isRegister ? "/login" : "/register"}>
            {isRegister ? "Sign in" : "Create an account"}
          </Link>
        </p>
      </div>
    </main>
  );
}
