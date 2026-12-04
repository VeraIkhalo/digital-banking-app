import type { ProblemDetails } from "./types";

export class ApiError extends Error {
  constructor(
    public status: number,
    public problem: ProblemDetails | null,
  ) {
    super(ApiError.messageFrom(status, problem));
  }

  /** Turns ProblemDetails (including per-field validation errors) into one readable message. */
  static messageFrom(status: number, problem: ProblemDetails | null): string {
    if (problem?.errors) {
      const messages = Object.values(problem.errors).flat();
      if (messages.length) return messages.join(" ");
    }
    return problem?.detail ?? problem?.title ?? `Request failed (${status})`;
  }
}

interface Options {
  method?: "GET" | "POST" | "PATCH";
  body?: unknown;
  idempotencyKey?: string;
}

/**
 * Browser-side call. Goes to our own Next.js route handler (/api/backend/...), which adds the
 * JWT from the httpOnly cookie and forwards to the .NET API.
 */
export async function api<T>(path: string, { method = "GET", body, idempotencyKey }: Options = {}) {
  const headers: Record<string, string> = { "Content-Type": "application/json" };
  if (idempotencyKey) headers["Idempotency-Key"] = idempotencyKey;

  const res = await fetch(`/api/backend${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (res.status === 401) {
    // Deliberately a full page load (not router.push): it drops all client state of the expired session.
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination
    window.location.assign("/login?expired=1");
    throw new ApiError(401, null);
  }

  const text = await res.text();
  const json = text ? JSON.parse(text) : null;
  if (!res.ok) throw new ApiError(res.status, json as ProblemDetails | null);

  return { data: json as T, replayed: res.headers.get("Idempotent-Replayed") === "true" };
}
