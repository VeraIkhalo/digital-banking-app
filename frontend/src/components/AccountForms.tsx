"use client";

import { useRouter } from "next/navigation";
import { useRef, useState, type FormEvent } from "react";
import { api, ApiError } from "@/lib/client-api";
import { formatNaira } from "@/lib/format";
import type { Account, Receipt } from "@/lib/types";
import { Alert, Button, Field, Input, Select } from "./ui";

export function OpenAccountForm() {
  const router = useRouter();
  const [message, setMessage] = useState<{ kind: "error" | "success"; text: string } | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setPending(true);
    setMessage(null);
    const type = new FormData(e.currentTarget).get("type");
    try {
      const { data } = await api<Account>("/accounts", { method: "POST", body: { type } });
      setMessage({ kind: "success", text: `${data.type} account ${data.accountNumber} opened.` });
      router.refresh(); // re-runs the Server Component so the new account appears
    } catch (err) {
      setMessage({ kind: "error", text: err instanceof ApiError ? err.message : "Something went wrong." });
    } finally {
      setPending(false);
    }
  }

  return (
    <form onSubmit={onSubmit} className="space-y-4">
      {message && <Alert kind={message.kind}>{message.text}</Alert>}
      <Field label="Account type">
        <Select name="type" defaultValue="Savings">
          <option value="Savings">Savings</option>
          <option value="Current">Current</option>
        </Select>
      </Field>
      <Button type="submit" disabled={pending}>{pending ? "Opening…" : "Open account"}</Button>
    </form>
  );
}

export function CashForm({ accounts }: { accounts: Account[] }) {
  const router = useRouter();
  const [message, setMessage] = useState<{ kind: "error" | "success"; text: string } | null>(null);
  const [pending, setPending] = useState(false);
  // One key per intended operation: a double-click or retry re-sends the SAME key, so the
  // API processes it once. A new key is generated after success or when the inputs change.
  const idempotencyKey = useRef<string | null>(null);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    // Two submit buttons share one form; the one that was clicked is the "submitter".
    const submitter = (e.nativeEvent as SubmitEvent).submitter as HTMLButtonElement | null;
    const action = submitter?.value === "withdraw" ? "withdraw" : "deposit";
    const form = new FormData(e.currentTarget);
    setPending(true);
    setMessage(null);
    try {
      const { data, replayed } = await api<Receipt>(`/accounts/${form.get("accountId")}/${action}`, {
        method: "POST",
        body: { amount: Number(form.get("amount")), narration: form.get("narration") || null },
        idempotencyKey: (idempotencyKey.current ??= crypto.randomUUID()),
      });
      setMessage({
        kind: "success",
        text: `${action === "deposit" ? "Deposited" : "Withdrew"} ${formatNaira(data.transaction.amount)}. New balance ${formatNaira(data.balanceAfter)}.${replayed ? " (already processed)" : ""}`,
      });
      idempotencyKey.current = null;
      router.refresh();
    } catch (err) {
      setMessage({ kind: "error", text: err instanceof ApiError ? err.message : "Something went wrong." });
    } finally {
      setPending(false);
    }
  }

  return (
    <form
      className="space-y-4"
      onChange={() => (idempotencyKey.current = null)}
      onSubmit={onSubmit}
    >
      {message && <Alert kind={message.kind}>{message.text}</Alert>}
      <Field label="Account">
        <Select name="accountId">
          {accounts.map((a) => (
            <option key={a.id} value={a.id}>
              {a.type} · {a.accountNumber} · {formatNaira(a.balance)}
            </option>
          ))}
        </Select>
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Amount (NGN)">
          <Input name="amount" type="number" min="0.01" step="0.01" required />
        </Field>
        <Field label="Narration (optional)">
          <Input name="narration" maxLength={200} />
        </Field>
      </div>
      <div className="flex gap-3">
        <Button type="submit" name="action" value="deposit" disabled={pending}>Deposit</Button>
        <Button type="submit" name="action" value="withdraw" variant="secondary" disabled={pending}>Withdraw</Button>
      </div>
    </form>
  );
}
