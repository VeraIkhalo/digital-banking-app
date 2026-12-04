import Link from "next/link";
import { Badge, Button, Card, Field, Input, Pagination, Select, Table } from "@/components/ui";
import { cn, formatDateTime, formatNaira } from "@/lib/format";
import { serverApi } from "@/lib/server-api";
import type { Account, Paged, StatementEntry } from "@/lib/types";

type Search = { from?: string; to?: string; type?: string; page?: string };

/**
 * Filters live in the URL (?from=&to=&type=&page=): bookmarkable, shareable, and the page
 * stays a Server Component. The filter form is a plain GET form, so no client JS is needed.
 */
export default async function AccountHistoryPage({ params, searchParams }: {
  params: Promise<{ id: string }>;
  searchParams: Promise<Search>;
}) {
  const { id } = await params;
  const search = await searchParams;

  const query = new URLSearchParams();
  if (search.from) query.set("from", search.from);
  if (search.to) query.set("to", search.to);
  if (search.type) query.set("type", search.type);
  query.set("page", search.page ?? "1");
  query.set("pageSize", "15");

  const [account, history] = await Promise.all([
    serverApi<Account>(`/api/accounts/${id}`),
    serverApi<Paged<StatementEntry>>(`/api/accounts/${id}/transactions?${query}`),
  ]);

  const hrefFor = (page: number) => {
    const q = new URLSearchParams(query);
    q.set("page", String(page));
    q.delete("pageSize");
    return `/accounts/${id}?${q}`;
  };

  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Link href="/dashboard" className="text-sm text-emerald-700 hover:underline">← Dashboard</Link>
          <h1 className="mt-1 text-2xl font-bold">
            {account.type} <span className="font-mono text-slate-500">{account.accountNumber}</span>
          </h1>
        </div>
        <div className="text-right">
          <Badge tone={account.status === "Active" ? "green" : "red"}>{account.status}</Badge>
          <p className="mt-1 text-2xl font-bold text-emerald-800">{formatNaira(account.balance)}</p>
        </div>
      </div>

      <Card title="Transaction history">
        <form className="mb-4 grid gap-3 sm:grid-cols-4 sm:items-end">
          <Field label="From"><Input type="date" name="from" defaultValue={search.from} /></Field>
          <Field label="To"><Input type="date" name="to" defaultValue={search.to} /></Field>
          <Field label="Type">
            <Select name="type" defaultValue={search.type ?? ""}>
              <option value="">All</option>
              <option value="Deposit">Deposit</option>
              <option value="Withdrawal">Withdrawal</option>
              <option value="Transfer">Transfer</option>
            </Select>
          </Field>
          <div className="flex gap-2">
            <Button type="submit">Filter</Button>
            <Link href={`/accounts/${id}`} className="rounded-lg border border-slate-300 px-4 py-2 text-sm">Reset</Link>
          </div>
        </form>

        <Table head={["Date", "Reference", "Type", "Counterparty", "Amount", "Balance"]} empty={history.items.length === 0}>
          {history.items.map((e) => (
            <tr key={`${e.transactionId}-${e.entryType}`}>
              <td className="whitespace-nowrap px-3 py-2 text-slate-600">{formatDateTime(e.createdAt)}</td>
              <td className="px-3 py-2 font-mono text-xs">
                {e.reference}
                {e.narration && <div className="font-sans text-slate-500">{e.narration}</div>}
              </td>
              <td className="px-3 py-2">
                {e.type} {e.isFlagged && <Badge tone="amber">Flagged</Badge>}
              </td>
              <td className="px-3 py-2 font-mono text-xs">{e.type === "Transfer" ? e.counterpartyAccountNumber : "Cash"}</td>
              <td className={cn("whitespace-nowrap px-3 py-2 font-medium", e.entryType === "Credit" ? "text-emerald-700" : "text-rose-700")}>
                {e.entryType === "Credit" ? "+" : "−"}{formatNaira(e.amount)}
              </td>
              <td className="whitespace-nowrap px-3 py-2">{formatNaira(e.balanceAfter)}</td>
            </tr>
          ))}
        </Table>
        <Pagination page={history.page} totalPages={history.totalPages} hrefFor={hrefFor} />
      </Card>
    </>
  );
}
