import { Suspense } from "react";
import { AuthForm } from "@/components/AuthForm";

export default function LoginPage({ searchParams }: { searchParams: Promise<{ expired?: string }> }) {
  // The form prerenders instantly; only the "session expired" notice depends on the URL.
  return (
    <Suspense fallback={<AuthForm mode="login" />}>
      <LoginWithNotice searchParams={searchParams} />
    </Suspense>
  );
}

async function LoginWithNotice({ searchParams }: { searchParams: Promise<{ expired?: string }> }) {
  const { expired } = await searchParams;
  return <AuthForm mode="login" notice={expired ? "Your session expired. Please sign in again." : undefined} />;
}
