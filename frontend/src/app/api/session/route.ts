import { NextRequest, NextResponse } from "next/server";
import { apiUrl, clientIp, TOKEN_COOKIE, USER_COOKIE, apiUnavailable, cookieOptions } from "@/lib/session";
import type { AuthResponse } from "@/lib/types";

export async function POST(request: NextRequest) {
  const isRegister = request.nextUrl.searchParams.has("register");
  const res = await fetch(apiUrl(`/api/auth/${isRegister ? "register" : "login"}`), {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-Forwarded-For": clientIp(request.headers),
      "X-Client-IP": clientIp(request.headers),
    },
    body: await request.text(),
    cache: "no-store",
  }).catch(() => null);
  if (!res) return apiUnavailable();

  const body = await res.json().catch(() => null);
  if (!res.ok) return NextResponse.json(body, { status: res.status });

  const auth = body as AuthResponse;
  const expires = new Date(auth.expiresAt);
  const response = NextResponse.json({ user: auth.user });
  response.cookies.set(TOKEN_COOKIE, auth.accessToken, cookieOptions(expires));
  response.cookies.set(USER_COOKIE, JSON.stringify(auth.user), cookieOptions(expires));
  return response;
}

export async function DELETE() {
  const response = NextResponse.json({ ok: true });
  response.cookies.delete(TOKEN_COOKIE);
  response.cookies.delete(USER_COOKIE);
  return response;
}
