import Link from "next/link";
import { Suspense } from "react";
import { LogoutButton } from "@/components/LogoutButton";
import { getSessionUser } from "@/lib/session";
import { redirect } from "next/navigation";

/**
 * Shell for every signed-in page. (app) is a route group: it adds a layout without a URL segment.
 * The shell itself is static (prerendered, instant); only the parts that read the session cookie
 * stream in behind <Suspense>. This is how Cache Components wants request data handled.
 */
export default function AppLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="min-h-screen">
      <header className="bg-emerald-900 text-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between px-4 py-3">
          <div className="flex items-center gap-6">
            <Link href="/dashboard" className="font-bold">Mini Digital Bank</Link>
            <nav className="flex gap-4 text-sm">
              <Link href="/dashboard" className="text-emerald-100 hover:text-white">Dashboard</Link>
              <Link href="/transfer" className="text-emerald-100 hover:text-white">Transfer</Link>
              <Suspense>
                <AdminLink />
              </Suspense>
            </nav>
          </div>
          <div className="flex items-center gap-4">
            <Suspense fallback={<span className="h-4 w-24 animate-pulse rounded bg-emerald-800" />}>
              <UserName />
            </Suspense>
            <LogoutButton />
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-6xl space-y-6 px-4 py-8">{children}</main>
    </div>
  );
}

async function UserName() {
  const user = await getSessionUser();
  if (!user) redirect("/login");
  return (
    <span className="hidden text-sm text-emerald-100 sm:inline">
      {user.fullName}{user.role === "Admin" && " · Admin"}
    </span>
  );
}

async function AdminLink() {
  const user = await getSessionUser();
  return user?.role === "Admin" ? (
    <Link href="/admin" className="text-emerald-100 hover:text-white">Admin</Link>
  ) : null;
}
