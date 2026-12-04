import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

export function proxy(request: NextRequest) {
  const token = request.cookies.get("db_token")?.value;
  if (!token) {
    const login = new URL("/login", request.url);
    return NextResponse.redirect(login);
  }

  if (request.nextUrl.pathname.startsWith("/admin")) {
    try {
      const user = JSON.parse(request.cookies.get("db_user")?.value ?? "{}");
      if (user.role !== "Admin") return NextResponse.redirect(new URL("/dashboard", request.url));
    } catch {
      return NextResponse.redirect(new URL("/login", request.url));
    }
  }

  return NextResponse.next();
}

export const config = {
  matcher: ["/", "/dashboard/:path*", "/transfer/:path*", "/accounts/:path*", "/admin/:path*"],
};
