import "server-only";
import { notFound, redirect } from "next/navigation";
import { API_UNAVAILABLE_MESSAGE, apiUrl, getToken } from "./session";
import type { ProblemDetails } from "./types";

export async function serverApi<T>(path: string): Promise<T> {
  const token = await getToken();
  if (!token) redirect("/login");

  const res = await fetch(apiUrl(path), {
    headers: { Authorization: `Bearer ${token}` },
    cache: "no-store",
  }).catch(() => {
    throw new Error(API_UNAVAILABLE_MESSAGE);
  });

  if (res.status === 401) redirect("/login?expired=1");
  if (res.status === 403) redirect("/dashboard");
  if (res.status === 404) notFound();
  if (!res.ok) {
    const problem = (await res.json().catch(() => null)) as ProblemDetails | null;
    throw new Error(problem?.detail ?? problem?.title ?? `API error ${res.status}`);
  }
  return (await res.json()) as T;
}
