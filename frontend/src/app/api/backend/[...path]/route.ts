import { NextRequest, NextResponse } from "next/server";
import { apiUrl, clientIp, TOKEN_COOKIE, USER_COOKIE, apiUnavailable } from "@/lib/session";

type Context = { params: Promise<{ path: string[] }> };

async function forward(request: NextRequest, { params }: Context) {
  if (request.method !== "GET") {
    const origin = request.headers.get("origin");
    if (origin && origin !== request.nextUrl.origin) {
      return NextResponse.json({ title: "Forbidden", detail: "Cross-origin request blocked." }, { status: 403 });
    }
  }

  const token = request.cookies.get(TOKEN_COOKIE)?.value;
  if (!token) return NextResponse.json({ title: "Unauthorized" }, { status: 401 });

  const { path } = await params;
  const url = apiUrl(`/api/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`);

  const headers: Record<string, string> = {
    Authorization: `Bearer ${token}`,
    "Content-Type": "application/json",
    "X-Forwarded-For": clientIp(request.headers),
    "X-Client-IP": clientIp(request.headers),
  };
  const idempotencyKey = request.headers.get("idempotency-key");
  if (idempotencyKey) headers["Idempotency-Key"] = idempotencyKey;

  const upstream = await fetch(url, {
    method: request.method,
    headers,
    body: request.method === "GET" ? undefined : await request.text(),
    cache: "no-store",
  }).catch(() => null);
  if (!upstream) return apiUnavailable();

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
