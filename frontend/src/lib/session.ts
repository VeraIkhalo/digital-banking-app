import "server-only";
import { cookies } from "next/headers";
import { NextResponse } from "next/server";
import type { User } from "./types";

export const apiUrl = (path: string) =>
  `${(process.env.API_URL ?? "http://localhost:5080").replace(/\/+$/, "")}${path}`;

export const TOKEN_COOKIE = "db_token";
export const USER_COOKIE = "db_user";

export const cookieOptions = (expiresAt: Date) => ({
  httpOnly: true,
  secure: process.env.NODE_ENV === "production",
  sameSite: "strict" as const,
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

export const API_UNAVAILABLE_MESSAGE = "The banking service is unavailable. Please try again shortly.";

export const apiUnavailable = () =>
  NextResponse.json(
    { title: "Service unavailable", status: 503, detail: API_UNAVAILABLE_MESSAGE },
    { status: 503 },
  );

export const clientIp = (headers: Headers) =>
  headers.get("x-real-ip") ?? headers.get("x-forwarded-for")?.split(",")[0]?.trim() ?? "";
