"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { api, ApiError } from "@/lib/client-api";
import type { AccountStatus } from "@/lib/types";
import { Button } from "./ui";

export function FreezeToggle({ accountId, status, accountNumber }: {
  accountId: string;
  status: AccountStatus;
  accountNumber: string;
}) {
  const router = useRouter();
  const [pending, setPending] = useState(false);
  const freezing = status === "Active";

  async function onClick() {
    const reason = window.prompt(`Reason for ${freezing ? "freezing" : "unfreezing"} account ${accountNumber}:`);
    if (!reason?.trim()) return;
    setPending(true);
    try {
      await api(`/admin/accounts/${accountId}/status`, {
        method: "PATCH",
        body: { status: freezing ? "Frozen" : "Active", reason },
      });
      router.refresh();
    } catch (err) {
      window.alert(err instanceof ApiError ? err.message : "Something went wrong.");
    } finally {
      setPending(false);
    }
  }

  return (
    <Button variant={freezing ? "danger" : "secondary"} className="px-3 py-1 text-xs" disabled={pending} onClick={onClick}>
      {freezing ? "Freeze" : "Unfreeze"}
    </Button>
  );
}
