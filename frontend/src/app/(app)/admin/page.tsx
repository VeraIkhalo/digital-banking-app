import Link from "next/link";
import { FreezeToggle } from "@/components/FreezeToggle";
import { Badge, Button, Card, Input, Pagination, Select, Table } from "@/components/ui";
import { cn, formatDateTime, formatNaira } from "@/lib/format";
import { serverApi } from "@/lib/server-api";
import type { AdminAccount, AdminUser, AuditLog, Paged, Transaction } from "@/lib/types";

const tabs = [
  { id: "accounts", label: "Accounts" },
  { id: "flagged", label: "Flagged transactions" },
  { id: "users", label: "Users" },
  { id: "audit", label: "Audit log" },
] as const;
type Tab = (typeof tabs)[number]["id"];
type Search = { tab?: string; page?: string; status?: string; search?: string; action?: string };

export default async function AdminPage({ searchParams }: { searchParams: Promise<Search> }) {
  const search = await searchParams;
  const tab: Tab = tabs.some((t) => t.id === search.tab) ? (search.tab as Tab) : "accounts";
  const page = search.page ?? "1";

  const hrefFor = (p: number) => {
    const q = new URLSearchParams(Object.entries(search).filter(([, v]) => v) as [string, string][]);
    q.set("tab", tab);
    q.set("page", String(p));
    return `/admin?${q}`;
  };

  return (
    <>
      <h1 className="text-2xl font-bold">Back office</h1>
      <nav className="flex gap-1 border-b border-slate-200">
        {tabs.map((t) => (
          <Link
            key={t.id}
            href={`/admin?tab=${t.id}`}
            className={cn(
              "-mb-px border-b-2 px-4 py-2 text-sm font-medium",
              t.id === tab ? "border-emerald-700 text-emerald-800" : "border-transparent text-slate-500 hover:text-slate-800",
            )}
          >
            {t.label}
          </Link>
        ))}
      </nav>

      {tab === "accounts" && <AccountsTab page={page} status={search.status} search={search.search} hrefFor={hrefFor} />}
      {tab === "flagged" && <FlaggedTab page={page} hrefFor={hrefFor} />}
      {tab === "users" && <UsersTab page={page} hrefFor={hrefFor} />}
      {tab === "audit" && <AuditTab page={page} action={search.action} hrefFor={hrefFor} />}
    </>
  );
}

type TabProps = { page: string; hrefFor: (p: number) => string };

async function AccountsTab({ page, status, search, hrefFor }: TabProps & { status?: string; search?: string }) {
  const q = new URLSearchParams({ page, pageSize: "20" });
  if (status) q.set("status", status);
  if (search) q.set("search", search);
  const data = await serverApi<Paged<AdminAccount>>(`/api/admin/accounts?${q}`);

  return (
    <Card title={`Accounts (${data.totalCount})`}>
      <form className="mb-4 flex flex-wrap gap-2">
        <input type="hidden" name="tab" value="accounts" />
        <Input name="search" placeholder="Account no., name or email" defaultValue={search} className="max-w-xs" />
        <Select name="status" defaultValue={status ?? ""} className="max-w-40">
          <option value="">Any status</option>
          <option value="Active">Active</option>
          <option value="Frozen">Frozen</option>
        </Select>
        <Button type="submit" variant="secondary">Search</Button>
      </form>
      <Table head={["Account", "Owner", "Type", "Balance", "Status", ""]} empty={data.items.length === 0}>
        {data.items.map((a) => (
          <tr key={a.id}>
            <td className="px-3 py-2 font-mono">{a.accountNumber}</td>
            <td className="px-3 py-2">
              {a.isSystemAccount ? <Badge>System cash account</Badge> : (
                <><div>{a.ownerName}</div><div className="text-xs text-slate-500">{a.ownerEmail}</div></>
              )}
            </td>
            <td className="px-3 py-2">{a.type}</td>
            <td className="whitespace-nowrap px-3 py-2">{formatNaira(a.balance)}</td>
            <td className="px-3 py-2"><Badge tone={a.status === "Active" ? "green" : "red"}>{a.status}</Badge></td>
            <td className="px-3 py-2 text-right">
              {!a.isSystemAccount && <FreezeToggle accountId={a.id} status={a.status} accountNumber={a.accountNumber} />}
            </td>
          </tr>
        ))}
      </Table>
      <Pagination page={data.page} totalPages={data.totalPages} hrefFor={hrefFor} />
    </Card>
  );
}

async function FlaggedTab({ page, hrefFor }: TabProps) {
  const data = await serverApi<Paged<Transaction>>(`/api/admin/transactions/flagged?page=${page}&pageSize=20`);
  return (
    <Card title={`Flagged transactions (${data.totalCount})`}>
      <Table head={["Date", "Reference", "From", "To", "Amount", "Narration"]} empty={data.items.length === 0}>
        {data.items.map((t) => (
          <tr key={t.id}>
            <td className="whitespace-nowrap px-3 py-2 text-slate-600">{formatDateTime(t.createdAt)}</td>
            <td className="px-3 py-2 font-mono text-xs">{t.reference}</td>
            <td className="px-3 py-2 font-mono">{t.fromAccountNumber}</td>
            <td className="px-3 py-2 font-mono">{t.toAccountNumber}</td>
            <td className="whitespace-nowrap px-3 py-2 font-semibold">{formatNaira(t.amount)}</td>
            <td className="px-3 py-2 text-slate-600">{t.narration}</td>
          </tr>
        ))}
      </Table>
      <Pagination page={data.page} totalPages={data.totalPages} hrefFor={hrefFor} />
    </Card>
  );
}

async function UsersTab({ page, hrefFor }: TabProps) {
  const data = await serverApi<Paged<AdminUser>>(`/api/admin/users?page=${page}&pageSize=20`);
  return (
    <Card title={`Users (${data.totalCount})`}>
      <Table head={["Name", "Email", "Role", "Accounts", "Joined"]} empty={data.items.length === 0}>
        {data.items.map((u) => (
          <tr key={u.id}>
            <td className="px-3 py-2">{u.fullName}</td>
            <td className="px-3 py-2">{u.email}</td>
            <td className="px-3 py-2"><Badge tone={u.role === "Admin" ? "amber" : "slate"}>{u.role}</Badge></td>
            <td className="px-3 py-2">{u.accountCount}</td>
            <td className="whitespace-nowrap px-3 py-2 text-slate-600">{formatDateTime(u.createdAt)}</td>
          </tr>
        ))}
      </Table>
      <Pagination page={data.page} totalPages={data.totalPages} hrefFor={hrefFor} />
    </Card>
  );
}

const auditActions = ["Login", "LoginFailed", "Register", "AccountOpened", "Deposit", "Withdrawal", "Transfer", "AccountFrozen", "AccountUnfrozen"];

async function AuditTab({ page, action, hrefFor }: TabProps & { action?: string }) {
  const q = new URLSearchParams({ page, pageSize: "25" });
  if (action) q.set("action", action);
  const data = await serverApi<Paged<AuditLog>>(`/api/admin/audit-logs?${q}`);
  return (
    <Card title={`Audit log (${data.totalCount})`}>
      <form className="mb-4 flex gap-2">
        <input type="hidden" name="tab" value="audit" />
        <Select name="action" defaultValue={action ?? ""} className="max-w-52">
          <option value="">All actions</option>
          {auditActions.map((a) => <option key={a} value={a}>{a}</option>)}
        </Select>
        <Button type="submit" variant="secondary">Filter</Button>
      </form>
      <Table head={["Time", "Action", "User", "Entity", "Details", "IP"]} empty={data.items.length === 0}>
        {data.items.map((l) => (
          <tr key={l.id}>
            <td className="whitespace-nowrap px-3 py-2 text-slate-600">{formatDateTime(l.createdAt)}</td>
            <td className="px-3 py-2"><Badge tone={l.action.includes("Failed") || l.action.includes("Frozen") ? "red" : "slate"}>{l.action}</Badge></td>
            <td className="px-3 py-2">{l.userEmail ?? <span className="text-slate-400">unknown</span>}</td>
            <td className="px-3 py-2 text-xs">{l.entityType}</td>
            <td className="max-w-xs truncate px-3 py-2 font-mono text-xs text-slate-600" title={l.details ?? ""}>{l.details}</td>
            <td className="px-3 py-2 font-mono text-xs">{l.ipAddress}</td>
          </tr>
        ))}
      </Table>
      <Pagination page={data.page} totalPages={data.totalPages} hrefFor={hrefFor} />
    </Card>
  );
}
