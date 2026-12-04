import Link from "next/link";
import { CashForm, OpenAccountForm } from "@/components/AccountForms";
import { Badge, Card } from "@/components/ui";
import { formatNaira } from "@/lib/format";
import { serverApi } from "@/lib/server-api";
import { getSessionUser } from "@/lib/session";
import type { Account } from "@/lib/types";

/** Server Component: fetches on the server with the user's token, so no loading spinner. */
export default async function DashboardPage() {
  const [user, accounts] = await Promise.all([getSessionUser(), serverApi<Account[]>("/api/accounts")]);
  const total = accounts.reduce((sum, a) => sum + a.balance, 0);

  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-sm text-slate-500">Welcome back,</p>
          <h1 className="text-2xl font-bold">{user?.fullName}</h1>
        </div>
        <div className="text-right">
          <p className="text-sm text-slate-500">Total balance</p>
          <p className="text-2xl font-bold text-emerald-800">{formatNaira(total)}</p>
        </div>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {accounts.map((a) => (
          <Link
            key={a.id}
            href={`/accounts/${a.id}`}
            className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm transition hover:border-emerald-400"
          >
            <div className="flex items-center justify-between">
              <span className="text-sm font-medium text-slate-600">{a.type}</span>
              <Badge tone={a.status === "Active" ? "green" : "red"}>{a.status}</Badge>
            </div>
            <p className="mt-3 text-2xl font-semibold">{formatNaira(a.balance)}</p>
            <p className="mt-1 font-mono text-sm tracking-wider text-slate-500">{a.accountNumber}</p>
            <p className="mt-3 text-xs font-medium text-emerald-700">View history →</p>
          </Link>
        ))}
        {accounts.length === 0 && (
          <p className="col-span-full rounded-xl border border-dashed border-slate-300 p-8 text-center text-slate-500">
            You don&apos;t have an account yet. Open one below to get started.
          </p>
        )}
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card title="Deposit or withdraw">
          {accounts.length ? <CashForm accounts={accounts} /> : <p className="text-sm text-slate-500">Open an account first.</p>}
        </Card>
        <Card title="Open a new account">
          <OpenAccountForm />
        </Card>
      </div>
    </>
  );
}
