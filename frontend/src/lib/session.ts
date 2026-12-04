import "server-only";
import { cookies } from "next/headers";
import type { User } from "./types";

/** Base URL of the .NET API. Server-side only: the browser never talks to the API directly. */
export const API_URL = process.env.API_URL ?? "http://localhost:5080";

export const TOKEN_COOKIE = "db_token";
export const USER_COOKIE = "db_user";

/** httpOnly: JavaScript in the page can't read it, so an XSS bug can't steal the token. */
export const cookieOptions = (expiresAt: Date) => ({
  httpOnly: true,
  secure: process.env.NODE_ENV === "production",
  sameSite: "strict" as const, // not sent on cross-site requests: first line of CSRF defense
  path: "/",
  expires: expiresAt,
});

export async function getSessionUser(): Promise<User | null> {
  const store = await cookies();
  if (!store.get(TOKEN_COOKIE)) return null;
  const raw = store.get(USER_COOKIE)?.value;
  if (!raw) return null;
  try {
    return JSON.parse(raw) as User;
  } catch {
    return null;
  }
}

export async function getToken(): Promise<string | undefined> {
  return (await cookies()).get(TOKEN_COOKIE)?.value;
}
