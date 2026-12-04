"use client";

import { Alert, Button } from "@/components/ui";

export default function AppError({ error, retry }: { error: unknown; retry: () => void }) {
  const message = error instanceof Error && error.message ? error.message : "Something went wrong.";
  return (
    <div className="mx-auto max-w-md space-y-4 py-16 text-center">
      <Alert>{message}</Alert>
      <Button onClick={() => retry()}>Try again</Button>
    </div>
  );
}
