# Mini Digital Banking App

A small but realistic banking system: an **ASP.NET Core (.NET 10) Web API** with a **Next.js** frontend.
Customers open accounts, deposit, withdraw and transfer money. Admins freeze accounts, review flagged
transfers and read the audit trail.

**Live demo:** <https://digital-banking-app-roan.vercel.app>. Register a customer account to try it. The API runs as a
container that scales to zero, so the first request after a quiet period can take a few seconds.

The focus is on correctness of money movement: **atomic transfers, a double-entry ledger, idempotency,
optimistic concurrency, limits and flagging**, all covered by automated tests against a real PostgreSQL database.

| | |
|---|---|
| **Backend** | ASP.NET Core Web API (.NET 10), C#, Entity Framework Core 10, PostgreSQL (Npgsql) |
| **Auth** | JWT access tokens with roles (`Customer`, `Admin`), PBKDF2 password hashing |
| **Validation / errors** | FluentValidation, RFC 7807 ProblemDetails everywhere |
| **Frontend** | Next.js 16 (App Router, Cache Components), React 19, TypeScript, Tailwind CSS 4 |
| **Tests** | xUnit, real PostgreSQL (throwaway database per run) |
| **Docs** | Swagger / OpenAPI at `/swagger` |

---

## Screenshots

> _Placeholders: add images to `docs/screenshots/` and they will render here._

| Login | Dashboard | Transfer |
|---|---|---|
| ![Login](docs/screenshots/login.png) | ![Dashboard](docs/screenshots/dashboard.png) | ![Transfer](docs/screenshots/transfer.png) |

| Transaction history | Admin: accounts | Admin: audit log |
|---|---|---|
| ![History](docs/screenshots/history.png) | ![Admin accounts](docs/screenshots/admin-accounts.png) | ![Audit log](docs/screenshots/admin-audit.png) |

---

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Node.js 22+ and npm
- PostgreSQL 14+: either installed locally **or** via Docker (a `docker-compose.yml` is included)

### 1. Database

**Option A: a locally installed PostgreSQL** (default port 5432). Store your connection string as a
[.NET user secret](https://learn.microsoft.com/aspnet/core/security/app-secrets). It lives in your user
profile, never in the repo:

```bash
cd backend
dotnet user-secrets set "ConnectionStrings:Default" \
  "Host=localhost;Port=5432;Database=digitalbanking;Username=postgres;Password=<your-password>" \
  --project src/DigitalBanking.Api
```

**Option B: Docker.** From the repo root, run `docker compose up -d`. This starts PostgreSQL 17 on host port
**5433**, which matches the default connection string in `appsettings.Development.json`, so nothing else is needed.

### 2. API

```bash
cd backend
dotnet tool restore                        # installs the pinned dotnet-ef tool
dotnet run --project src/DigitalBanking.Api
```

- Swagger UI: <http://localhost:5080/swagger>
- In Development the API **applies migrations automatically** and seeds an admin user:
  `admin@digitalbank.local` / `Admin@12345` (change it in `appsettings.Development.json` or via `Seed__*` env vars).
- To apply migrations manually: `dotnet ef database update --project src/DigitalBanking.Api`

### 3. Frontend

```bash
cd frontend
cp .env.example .env.local                 # API_URL=http://localhost:5080
npm install
npm run dev
```

Open <http://localhost:3000>. Register a customer, open an account, deposit, then transfer to a second
account (open another one or register a second user). Sign in as the admin to see the back office.

### 4. Tests

```bash
cd backend
dotnet test
```

The tests create a uniquely named database (`digitalbanking_tests_…`) on the same server as the API's
connection string, run the real migrations, and drop it at the end. To point them elsewhere, set
`TEST_DB_CONNECTION`.

---

## Architecture

```mermaid
flowchart LR
    B[Browser] -->|"cookies (httpOnly JWT)"| N["Next.js server<br/>pages + /api/backend proxy"]
    N -->|"Authorization: Bearer JWT"| A[ASP.NET Core API]
    A --> C[Controllers] --> S[Services] --> D[(PostgreSQL)]
```

**Backend: layered, Controllers → Services → Data**

```
backend/
├── src/DigitalBanking.Api/
│   ├── Controllers/     HTTP only: bind input, read the caller from the JWT, call a service, shape the response
│   ├── Services/        Business rules. LedgerService is the ONLY code that changes balances
│   ├── Data/            AppDbContext, entity configurations, migrations, dev seeder
│   ├── Entities/        EF Core entities (never returned from the API)
│   ├── DTOs/            Request/response records: the API's public contract
│   ├── Validators/      FluentValidation rules (run by a global action filter)
│   ├── Middleware/      Global exception handler → ProblemDetails
│   ├── Auth/            JWT settings, token creation, claim helpers, policies
│   └── Common/          Exceptions, options (limits), Caller
└── tests/DigitalBanking.Tests/   xUnit: validation rules, idempotency, concurrency, atomicity, ledger
```

**Frontend: BFF (Backend-for-Frontend)**

```
frontend/src/
├── app/(app)/           Signed-in pages: dashboard, transfer, accounts/[id], admin (Server Components)
├── app/api/session      Login/register/logout: stores the JWT in an httpOnly cookie
├── app/api/backend/...  Proxy: adds the Bearer token and forwards to the .NET API
├── components/          Forms (Client Components) and UI primitives
├── lib/                 Typed API clients (server + browser), types, formatting
└── proxy.ts             Redirects signed-out users (UX only; the API enforces security)
```

The browser never sees the JWT. It lives in an `httpOnly`, `SameSite=Strict` cookie that JavaScript can't read
(XSS can't steal it). State-changing proxy calls also check the `Origin` header (CSRF defense in depth).
Read-only pages are Server Components that fetch on the server. Forms are Client Components that POST
through the proxy and then call `router.refresh()`.

### Data model

| Table | Purpose |
|---|---|
| `Users` | Customers and admins. Email unique (stored lower-case). Role stored as text |
| `Accounts` | 10-digit unique `AccountNumber`, `Balance numeric(18,2)`, `Status`, `RowVersion` (PostgreSQL `xmin`). Includes one **system cash account** (`1000000000`) |
| `Transactions` | The business event: type, amount, from/to, `IdempotencyKey` (unique), `RequestHash`, `IsFlagged` |
| `LedgerEntries` | Exactly two per transaction (Debit + Credit) with `BalanceAfter`. **Append-only** |
| `AuditLogs` | Who did what, to what, from which IP. **Append-only**, details as `jsonb` |

All money is `decimal` in C# and `numeric(18,2)` in PostgreSQL. All timestamps are UTC (`timestamptz`).

### API

All routes are under `/api` and require a JWT except register/login. Errors are always `application/problem+json`.

| Method | Route | Notes |
|---|---|---|
| POST | `/auth/register`, `/auth/login` | Returns `{ accessToken, expiresAt, user }` |
| GET | `/auth/me` | Current user |
| GET / POST | `/accounts` | List own accounts / open one (`{ "type": "Savings" }`) |
| GET | `/accounts/{id}` | Own account (admins: any) |
| POST | `/accounts/{id}/deposit`, `/accounts/{id}/withdraw` | `{ amount, narration }`; optional `Idempotency-Key` |
| POST | `/transfers` | `{ fromAccountId, toAccountNumber, amount, narration }`; **`Idempotency-Key` required** |
| GET | `/accounts/{id}/transactions` | `?from=2026-12-01&to=2026-12-31&type=Transfer&page=1&pageSize=20` |
| GET | `/admin/users`, `/admin/accounts` | Paged; accounts filter by `status`, `search` |
| PATCH | `/admin/accounts/{id}/status` | `{ "status": "Frozen", "reason": "…" }` |
| GET | `/admin/transactions/flagged`, `/admin/audit-logs` | Paged; audit logs filter by `action`, `userId`, dates |

Status codes: `400` invalid input, `401` no/invalid token, `403` wrong role, `404` not found **or not yours**,
`409` concurrency conflict, `422` business rule violated (e.g. insufficient funds).

---

## Design decisions

### 1. Atomic transfers

Every money movement runs inside **one explicit database transaction** (`BeginTransactionAsync` → `SaveChangesAsync`
→ `CommitAsync`) that contains:
the balance updates, the `Transaction` row, both `LedgerEntries`, and the `AuditLog` entry.
If anything throws (a rule violation, a constraint, a crash), the transaction is disposed without commit and
PostgreSQL rolls **everything** back. There is never a debit without its credit, or money moved without a record.
This includes the system cash account, whose balance is updated with raw SQL: it runs on the same connection and
transaction, so it rolls back too (`Failure_during_deposit_also_rolls_back_the_cash_account_update`).

### 2. Double-entry ledger

Each movement writes exactly **two ledger entries for the same amount: one Debit, one Credit**. So
`Σ credits − Σ debits = 0`, both per transaction and across the whole ledger.

| Movement | Debit (money leaves) | Credit (money arrives) |
|---|---|---|
| Deposit | System cash account | Customer account |
| Withdrawal | Customer account | System cash account |
| Transfer | Sender | Receiver |

The cash account is created by the migration (`HasData`), so it exists in every environment. It is allowed to go
negative because it mirrors the money customers hold. That gives an easy invariant check: **the sum of all
account balances is always zero**, and each account's balance equals the sum of its own entries (both are tested).
Entries store `BalanceAfter`, so statements need no re-summing.

The ledger is **append-only**, enforced twice: `AppDbContext.SaveChanges` refuses to update or delete a
`LedgerEntry`/`AuditLog`, and a PostgreSQL trigger blocks `UPDATE`/`DELETE` even from raw SQL. A mistake is fixed
with a new reversing entry, never by editing history.

### 3. Idempotency

`POST /transfers` requires an `Idempotency-Key` header. The client generates one UUID per *intended* transfer and
re-sends the same key when it retries after a timeout or a double-click.

- The key is stored on the `Transaction` with a **unique index**, together with the initiating user and a SHA-256
  hash of the request (operation, accounts, amount, narration).
- **Seen before, same user, same request**: return the **original result** (same status and body, rebuilt from the
  stored ledger) plus an `Idempotent-Replayed: true` header. No money moves.
- **Seen before, different request or different user**: `422`. A reused key is a client bug, and we never return
  another user's data.
- **Two identical requests at the same instant**: both miss the first lookup, but the unique index lets only one
  commit. The loser rolls back and returns the winner's result (tested with 5 parallel requests).
- Failed attempts (e.g. insufficient funds) are not stored, so the same key can be retried once the problem is fixed.

Deposits and withdrawals accept the header optionally, with the same behaviour.

### 4. Concurrency

`Accounts.RowVersion` maps to PostgreSQL's system column **`xmin`**, which changes on every row update. EF Core adds
`WHERE "Id" = @id AND xmin = @original` to each `UPDATE`. If another request changed the account in between, zero rows
match and EF throws `DbUpdateConcurrencyException`.

- `LedgerService` then rolls back, clears the change tracker (forgetting the stale balance), and **retries once**
  from a fresh read. A second conflict returns a clean **`409 Conflict`** ("please try again").
- This is what prevents overspending: two transfers that both read a balance of 1,000 can't both write. The test
  `Simultaneous_transfers_can_never_overspend` fires 10 parallel 300-naira transfers at a 1,000 balance. At most 3
  succeed and the balance never goes negative.
- The same mechanism protects the daily limit: concurrent transfers from one account conflict on that account's row,
  so the loser re-checks the limit with the winner's transfer included.
- **The cash account is the exception.** Every deposit touches it, so optimistic locking would make unrelated
  customers conflict. It is updated with an atomic `UPDATE … SET "Balance" = "Balance" + @x RETURNING "Balance"`,
  which row-locks and serializes without conflicts.
- Updates happen in primary-key order, so two opposite transfers (A→B, B→A) can't deadlock. Deadlock and
  serialization errors are still treated as retryable, as a safety net.
- Last line of defense: a `CHECK` constraint makes a negative customer balance impossible at the database level.

### 5. Validation and limits

Input validation (FluentValidation, `400`) and business rules (`LedgerService`, `422`) are separate layers. The
service re-checks the amount, so it is safe whoever calls it.

- Amount `> 0`, at most 2 decimal places (no fractions of a kobo).
- **No overdraft**: balance must cover the amount (plus the DB `CHECK` constraint).
- **Frozen accounts**: no deposit, withdrawal or transfer into or out of a frozen account.
- **Same account**: rejected. The destination must exist and can't be the system account.
- **Ownership**: money only moves out of the caller's own account. Someone else's account returns `404`, not
  `403`, so we don't even confirm that it exists.
- **Daily limit**: outgoing transfers per account per day ≤ **NGN 500,000**. "Day" means the **Africa/Lagos**
  calendar day, not UTC. Deposits and incoming transfers don't count.
- **Flagging**: a single transfer **> NGN 1,000,000** is saved with `IsFlagged = true` and listed in
  `/admin/transactions/flagged`.
- Limits live in configuration (`Banking` section) and are validated at startup.

> **Note on the spec:** with the default limits, a single transfer above NGN 1,000,000 can never pass the
> 500,000 daily limit, so nothing is ever flagged. Both values are configurable. The flagging test raises the
> daily limit to prove the rule works. A real bank would normally set the flag threshold **below** the limit
> (e.g. flag above 250,000).

### Other decisions

- **Audit log (rule 6)**: logins (including failed ones and the reason), registrations, account opening, every
  money movement and freeze/unfreeze (with a required reason). Entries are written in the **same transaction** as
  the change they describe.
- **Auth**: register always creates a `Customer`; the first admin is seeded from configuration. Login returns the
  same message for an unknown email and a wrong password, and still runs a hash check for unknown emails, so
  response timing doesn't reveal which emails exist. JWT clock skew is 30 s, not the default 5 min.
- **Deny by default**: a fallback authorization policy requires authentication on every endpoint unless it is
  marked `[AllowAnonymous]`.
- **Time is injected** (`TimeProvider`), so tests can control "today" for the daily limit.
- **Why a real database in tests**: EF's InMemory provider has no transactions, no `xmin`, no unique index or
  trigger enforcement. Tests of these rules would pass for the wrong reasons.

### Known limitations / next steps

- Access tokens only (30 min); no refresh tokens or revocation list yet.
- Money is sent as a JSON number. That's safe for display at these magnitudes, but a public API should send
  strings to avoid floating-point issues in clients.
- Failed attempts aren't persisted as `Failed` transactions. Adding them would help fraud analytics.
- Rate limiting on `/auth/login` (ASP.NET Core's built-in rate limiter) would be the next security addition.

See [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for deployment notes.
