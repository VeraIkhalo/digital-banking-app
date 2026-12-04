import { NextRequest, NextResponse } from "next/server";
import { API_URL, TOKEN_COOKIE, USER_COOKIE } from "@/lib/session";

type Context = { params: Promise<{ path: string[] }> };

/**
 * BFF proxy: /api/backend/<path> -> {API_URL}/api/<path>
 * Adds "Authorization: Bearer <jwt>" from the httpOnly cookie and forwards the Idempotency-Key.
 */
async function forward(request: NextRequest, { params }: Context) {
  // CSRF defense for state-changing calls: the request must come from our own origin.
  // (SameSite=strict cookies are the first layer; this is the second.)
  if (request.method !== "GET") {
    const origin = request.headers.get("origin");
    if (origin && origin !== request.nextUrl.origin) {
      return NextResponse.json({ title: "Forbidden", detail: "Cross-origin request blocked." }, { status: 403 });
    }
  }

  const token = request.cookies.get(TOKEN_COOKIE)?.value;
  if (!token) return NextResponse.json({ title: "Unauthorized" }, { status: 401 });

  const { path } = await params;
  const url = `${API_URL}/api/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`;

  const headers: Record<string, string> = {
    Authorization: `Bearer ${token}`,
    "Content-Type": "application/json",
    "X-Forwarded-For": request.headers.get("x-forwarded-for") ?? "",
  };
  const idempotencyKey = request.headers.get("idempotency-key");
  if (idempotencyKey) headers["Idempotency-Key"] = idempotencyKey;

  const upstream = await fetch(url, {
    method: request.method,
    headers,
    body: request.method === "GET" ? undefined : await request.text(),
    cache: "no-store",
  });

  const body = await upstream.text();
  const response = new NextResponse(body || null, {
    status: upstream.status,
    headers: { "Content-Type": upstream.headers.get("content-type") ?? "application/json" },
  });

  const replayed = upstream.headers.get("idempotent-replayed");
  if (replayed) response.headers.set("Idempotent-Replayed", replayed);

  if (upstream.status === 401) {
    response.cookies.delete(TOKEN_COOKIE);
    response.cookies.delete(USER_COOKIE);
  }
  return response;
}

export { forward as GET, forward as POST, forward as PATCH };
