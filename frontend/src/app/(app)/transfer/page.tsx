import { TransferForm } from "@/components/TransferForm";
import { Card } from "@/components/ui";
import { serverApi } from "@/lib/server-api";
import type { Account } from "@/lib/types";

export default async function TransferPage() {
  const accounts = await serverApi<Account[]>("/api/accounts");
  return (
    <div className="mx-auto max-w-xl space-y-6">
      <h1 className="text-2xl font-bold">Send money</h1>
      <Card>
        {accounts.length ? (
          <TransferForm accounts={accounts.filter((a) => a.status === "Active")} />
        ) : (
          <p className="text-sm text-slate-500">Open an account on the dashboard first.</p>
        )}
      </Card>
      <p className="text-xs text-slate-500">
        Daily limit: NGN 500,000 per account. Transfers above NGN 1,000,000 are flagged for review.
      </p>
    </div>
  );
}
