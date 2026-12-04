"use client";

import { Alert, Button } from "@/components/ui";

/** Error boundary for signed-in pages: shows the API's message instead of a blank screen. */
export default function AppError({ error, retry }: { error: unknown; retry: () => void }) {
  const message = error instanceof Error && error.message ? error.message : "Something went wrong.";
  return (
    <div className="mx-auto max-w-md space-y-4 py-16 text-center">
      <Alert>{message}</Alert>
      <Button onClick={() => retry()}>Try again</Button>
    </div>
  );
}
