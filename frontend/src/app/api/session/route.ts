import { NextRequest, NextResponse } from "next/server";
import { API_URL, TOKEN_COOKIE, USER_COOKIE, cookieOptions } from "@/lib/session";
import type { AuthResponse } from "@/lib/types";

/**
 * POST /api/session         { email, password }            -> login
 * POST /api/session?register { fullName, email, password } -> register (+ login)
 * DELETE /api/session                                       -> logout
 *
 * The API's JWT is stored in an httpOnly cookie and is never returned to the browser.
 */
export async function POST(request: NextRequest) {
  const isRegister = request.nextUrl.searchParams.has("register");
  const res = await fetch(`${API_URL}/api/auth/${isRegister ? "register" : "login"}`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      // Pass the real client IP so the API's audit log records it.
      "X-Forwarded-For": request.headers.get("x-forwarded-for") ?? "",
    },
    body: await request.text(),
    cache: "no-store",
  });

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
