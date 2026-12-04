import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

/**
 * Runs before protected pages render. UX only: sends signed-out visitors to /login and
 * non-admins away from /admin. Real security is the API, which checks the JWT, the role
 * and account ownership on every request.
 */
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
