"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useRef, useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/client-api";
import { formatDateTime, formatNaira } from "@/lib/format";
import type { Account, Receipt } from "@/lib/types";
import { Alert, Button, Field, Input, Select } from "./ui";

export function TransferForm({ accounts }: { accounts: Account[] }) {
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [receipt, setReceipt] = useState<{ data: Receipt; replayed: boolean } | null>(null);
  const [pending, setPending] = useState(false);

  // The Idempotency-Key identifies ONE intended transfer. If the network drops and the user
  // clicks again, the same key is re-sent and the API returns the original result instead of
  // sending the money twice. Changing any field means a new intended transfer -> new key.
  // Created lazily on first submit (not during render, which must stay pure).
  const idempotencyKey = useRef<string | null>(null);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (pending) return;
    const form = new FormData(e.currentTarget);
    setPending(true);
    setError(null);
    try {
      const result = await api<Receipt>("/transfers", {
        method: "POST",
        idempotencyKey: (idempotencyKey.current ??= crypto.randomUUID()),
        body: {
          fromAccountId: form.get("fromAccountId"),
          toAccountNumber: String(form.get("toAccountNumber")).trim(),
          amount: Number(form.get("amount")),
          narration: form.get("narration") || null,
        },
      });
      setReceipt(result);
      idempotencyKey.current = null;
      router.refresh();
    } catch (err) {
      // Keep the same key: retrying this exact transfer is safe.
      setError(err instanceof ApiError ? err.message : "Network error. It's safe to try again.");
    } finally {
      setPending(false);
    }
  }

  if (receipt) {
    const t = receipt.data.transaction;
    return (
      <div className="space-y-4">
        <Alert kind="success">Transfer successful{receipt.replayed && " (this request had already been processed)"}.</Alert>
        {t.isFlagged && <Alert kind="warning">This transfer has been flagged for routine review.</Alert>}
        <dl className="grid grid-cols-2 gap-y-2 text-sm">
          <dt className="text-slate-500">Reference</dt><dd className="font-mono">{t.reference}</dd>
          <dt className="text-slate-500">Amount</dt><dd className="font-semibold">{formatNaira(t.amount)}</dd>
          <dt className="text-slate-500">To</dt><dd className="font-mono">{t.toAccountNumber}</dd>
          <dt className="text-slate-500">Date</dt><dd>{formatDateTime(t.createdAt)}</dd>
          <dt className="text-slate-500">Balance after</dt><dd>{formatNaira(receipt.data.balanceAfter)}</dd>
          {t.narration && (<><dt className="text-slate-500">Narration</dt><dd>{t.narration}</dd></>)}
        </dl>
        <div className="flex gap-3">
          <Button onClick={() => setReceipt(null)}>New transfer</Button>
          <Link href={`/accounts/${receipt.data.accountId}`} className="rounded-lg border border-slate-300 px-4 py-2 text-sm">
            View history
          </Link>
        </div>
      </div>
    );
  }

  return (
    <form onSubmit={onSubmit} onChange={() => (idempotencyKey.current = null)} className="space-y-4">
      {error && <Alert>{error}</Alert>}
      <Field label="From">
        <Select name="fromAccountId" required>
          {accounts.map((a) => (
            <option key={a.id} value={a.id}>
              {a.type} · {a.accountNumber} · {formatNaira(a.balance)}
            </option>
          ))}
        </Select>
      </Field>
      <Field label="To account number">
        <Input name="toAccountNumber" inputMode="numeric" pattern="[0-9]{10}" maxLength={10} required
          title="10-digit account number" className="font-mono tracking-wider" />
      </Field>
      <Field label="Amount (NGN)">
        <Input name="amount" type="number" min="0.01" step="0.01" required />
      </Field>
      <Field label="Narration (optional)">
        <Input name="narration" maxLength={200} />
      </Field>
      <Button type="submit" disabled={pending || accounts.length === 0} className="w-full">
        {pending ? "Sending…" : "Send money"}
      </Button>
    </form>
  );
}
