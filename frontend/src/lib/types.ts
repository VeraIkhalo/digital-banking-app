// Mirrors the backend DTOs (backend/src/DigitalBanking.Api/DTOs).
// Money arrives as a JSON number; the API rounds to 2 decimals, and we only display it.

export type Role = "Customer" | "Admin";
export type AccountType = "Savings" | "Current";
export type AccountStatus = "Active" | "Frozen";
export type TransactionType = "Deposit" | "Withdrawal" | "Transfer";

export interface User {
  id: string;
  fullName: string;
  email: string;
  role: Role;
  createdAt: string;
}

export interface AuthResponse {
  accessToken: string;
  tokenType: string;
  expiresAt: string;
  user: User;
}

export interface Account {
  id: string;
  accountNumber: string;
  type: AccountType;
  balance: number;
  status: AccountStatus;
  createdAt: string;
}

export interface Transaction {
  id: string;
  reference: string;
  type: TransactionType;
  amount: number;
  fromAccountNumber: string;
  toAccountNumber: string;
  status: string;
  narration: string | null;
  isFlagged: boolean;
  createdAt: string;
}

export interface Receipt {
  transaction: Transaction;
  accountId: string;
  balanceAfter: number;
}

export interface StatementEntry {
  transactionId: string;
  reference: string;
  type: TransactionType;
  entryType: "Debit" | "Credit";
  amount: number;
  balanceAfter: number;
  counterpartyAccountNumber: string;
  narration: string | null;
  isFlagged: boolean;
  createdAt: string;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AdminUser {
  id: string;
  fullName: string;
  email: string;
  role: Role;
  accountCount: number;
  createdAt: string;
}

export interface AdminAccount {
  id: string;
  accountNumber: string;
  type: AccountType;
  balance: number;
  status: AccountStatus;
  isSystemAccount: boolean;
  ownerId: string | null;
  ownerName: string | null;
  ownerEmail: string | null;
  createdAt: string;
}

export interface AuditLog {
  id: string;
  userId: string | null;
  userEmail: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  details: string | null;
  ipAddress: string | null;
  createdAt: string;
}

/** RFC 7807 error body returned by the API for every failure. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
  traceId?: string;
}
