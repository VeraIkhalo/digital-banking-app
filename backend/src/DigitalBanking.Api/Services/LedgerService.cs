using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DigitalBanking.Api.Common;
using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DigitalBanking.Api.Services;

public record MoneyMovementResult(TransactionReceiptDto Receipt, bool IsReplay);

public interface ILedgerService
{
    Task<MoneyMovementResult> DepositAsync(Caller caller, Guid accountId, AmountRequest request, string? idempotencyKey, CancellationToken ct);
    Task<MoneyMovementResult> WithdrawAsync(Caller caller, Guid accountId, AmountRequest request, string? idempotencyKey, CancellationToken ct);
    Task<MoneyMovementResult> TransferAsync(Caller caller, TransferRequest request, string idempotencyKey, CancellationToken ct);
}

/// <summary>
/// The ONLY place where balances change. Every money movement:
///  1. is idempotent (optional key for deposit/withdraw, mandatory for transfers),
///  2. runs in ONE database transaction (balances + transaction record + 2 ledger entries + audit log),
///  3. is protected by optimistic concurrency (Account.RowVersion = xmin), retried once on conflict,
///  4. writes a Debit and a Credit of the same amount (double entry: they sum to zero).
/// </summary>
public class LedgerService(
    AppDbContext db,
    IAuditService audit,
    TimeProvider time,
    IOptions<BankingOptions> options,
    ILogger<LedgerService> logger) : ILedgerService
{
    /// <summary>First try + one retry, as required by business rule 4.</summary>
    private const int MaxAttempts = 2;

    private readonly BankingOptions _options = options.Value;

    // ===================================================================== public API

    public Task<MoneyMovementResult> DepositAsync(Caller caller, Guid accountId, AmountRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var amount = request.Amount;
        var narration = Clean(request.Narration);
        var hash = HashRequest("Deposit", accountId.ToString(), amount, narration);

        return ExecuteAsync(caller, idempotencyKey, hash, async () =>
        {
            GuardAmount(amount);
            var account = await LoadOwnedAccountAsync(caller, accountId, ct);
            EnsureActive(account, "Account");

            // Double entry: the bank's cash account is debited, the customer is credited.
            var cashBalanceAfter = await AdjustCashBalanceAsync(-amount, ct);
            account.Balance += amount;

            return Record(caller, TransactionType.Deposit, amount, narration, idempotencyKey, hash,
                fromAccountId: SystemAccounts.CashAccountId, fromBalanceAfter: cashBalanceAfter,
                toAccountId: account.Id, toBalanceAfter: account.Balance,
                isFlagged: false, auditAction: AuditActions.Deposit);
        }, ct);
    }

    public Task<MoneyMovementResult> WithdrawAsync(Caller caller, Guid accountId, AmountRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var amount = request.Amount;
        var narration = Clean(request.Narration);
        var hash = HashRequest("Withdrawal", accountId.ToString(), amount, narration);

        return ExecuteAsync(caller, idempotencyKey, hash, async () =>
        {
            GuardAmount(amount);
            var account = await LoadOwnedAccountAsync(caller, accountId, ct);
            EnsureActive(account, "Account");
            EnsureSufficientFunds(account, amount);

            // Double entry: the customer is debited, the bank's cash account is credited.
            account.Balance -= amount;
            var cashBalanceAfter = await AdjustCashBalanceAsync(amount, ct);

            return Record(caller, TransactionType.Withdrawal, amount, narration, idempotencyKey, hash,
                fromAccountId: account.Id, fromBalanceAfter: account.Balance,
                toAccountId: SystemAccounts.CashAccountId, toBalanceAfter: cashBalanceAfter,
                isFlagged: false, auditAction: AuditActions.Withdrawal);
        }, ct);
    }

    public Task<MoneyMovementResult> TransferAsync(Caller caller, TransferRequest request, string idempotencyKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new BadRequestException("The Idempotency-Key header is required for transfers.");

        var amount = request.Amount;
        var narration = Clean(request.Narration);
        var toNumber = request.ToAccountNumber.Trim();
        var hash = HashRequest("Transfer", $"{request.FromAccountId}>{toNumber}", amount, narration);

        return ExecuteAsync(caller, idempotencyKey, hash, async () =>
        {
            GuardAmount(amount);

            var from = await LoadOwnedAccountAsync(caller, request.FromAccountId, ct);

            var to = await db.Accounts.SingleOrDefaultAsync(a => a.AccountNumber == toNumber, ct);
            if (to is null || to.IsSystemAccount)
                throw new NotFoundException("Destination account not found.");

            if (from.Id == to.Id)
                throw new BusinessRuleException("You cannot transfer to the same account.");

            EnsureActive(from, "Source account");
            EnsureActive(to, "Destination account");
            EnsureSufficientFunds(from, amount);
            await EnsureWithinDailyLimitAsync(from.Id, amount, ct);

            var isFlagged = amount > _options.FlagThreshold;
            if (isFlagged)
                logger.LogWarning("Transfer of {Amount} from {AccountId} flagged for review", amount, from.Id);

            from.Balance -= amount;
            to.Balance += amount;

            return Record(caller, TransactionType.Transfer, amount, narration, idempotencyKey, hash,
                fromAccountId: from.Id, fromBalanceAfter: from.Balance,
                toAccountId: to.Id, toBalanceAfter: to.Balance,
                isFlagged: isFlagged, auditAction: AuditActions.Transfer);
        }, ct);
    }

    // ===================================================================== the engine

    /// <summary>
    /// Shared skeleton for every money movement: idempotency lookup, DB transaction, save,
    /// commit, and the retry-once policy for concurrency conflicts.
    /// <paramref name="work"/> loads accounts, validates, mutates balances and stages entities.
    /// It must not call SaveChanges itself.
    /// </summary>
    private async Task<MoneyMovementResult> ExecuteAsync(
        Caller caller, string? idempotencyKey, string requestHash, Func<Task<Transaction>> work, CancellationToken ct)
    {
        idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        // Fast path: we've seen this key before -> return the original result, move no money.
        if (idempotencyKey is not null &&
            await TryReplayAsync(caller, idempotencyKey, requestHash, ct) is { } replay)
            return replay;

        for (var attempt = 1; ; attempt++)
        {
            await using var dbTransaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var transaction = await work();
                await db.SaveChangesAsync(ct);         // UPDATE ... WHERE "Id" = @id AND xmin = @originalXmin
                await dbTransaction.CommitAsync(ct);   // all-or-nothing (business rule 1)
                return new MoneyMovementResult(await BuildReceiptAsync(transaction.Id, ct), IsReplay: false);
            }
            catch (Exception ex) when (IsConcurrencyConflict(ex))
            {
                await dbTransaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();              // forget stale balances; next attempt re-reads them

                if (attempt >= MaxAttempts)
                {
                    logger.LogWarning("Concurrency conflict persisted after {Attempts} attempts", attempt);
                    throw new ConflictException("The account was updated by another operation at the same time. Please try again.");
                }
                logger.LogInformation("Concurrency conflict on attempt {Attempt}; retrying", attempt);
            }
            catch (DbUpdateException ex) when (idempotencyKey is not null && IsIdempotencyKeyViolation(ex))
            {
                // Two identical requests raced past the fast-path check. The unique index let
                // exactly one of them commit; this one rolls back and returns the winner's result.
                await dbTransaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                return await TryReplayAsync(caller, idempotencyKey, requestHash, ct)
                       ?? throw new ConflictException("A request with this Idempotency-Key is already being processed.");
            }
            catch
            {
                // Business rule failed (insufficient funds, frozen, ...) or a real error.
                // Disposing the DB transaction without Commit rolls everything back.
                db.ChangeTracker.Clear();
                throw;
            }
        }
    }

    /// <summary>Stage the Transaction, its two ledger entries and the audit entry (saved by ExecuteAsync).</summary>
    private Transaction Record(
        Caller caller, TransactionType type, decimal amount, string? narration,
        string? idempotencyKey, string requestHash,
        Guid fromAccountId, decimal fromBalanceAfter,
        Guid toAccountId, decimal toBalanceAfter,
        bool isFlagged, string auditAction)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var transaction = new Transaction
        {
            Id = Guid.CreateVersion7(),
            Reference = GenerateReference(now),
            Type = type,
            Amount = amount,
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            Status = TransactionStatus.Completed,
            IdempotencyKey = idempotencyKey?.Trim() is { Length: > 0 } k ? k : null,
            RequestHash = requestHash,
            InitiatedByUserId = caller.UserId,
            Narration = narration,
            IsFlagged = isFlagged,
            CreatedAt = now
        };

        // Double entry: one Debit and one Credit for the same amount -> signed sum is zero.
        transaction.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.CreateVersion7(), AccountId = fromAccountId, EntryType = LedgerEntryType.Debit,
            Amount = amount, BalanceAfter = fromBalanceAfter, CreatedAt = now
        });
        transaction.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.CreateVersion7(), AccountId = toAccountId, EntryType = LedgerEntryType.Credit,
            Amount = amount, BalanceAfter = toBalanceAfter, CreatedAt = now
        });

        db.Transactions.Add(transaction);

        audit.Add(caller.UserId, auditAction, nameof(Transaction), transaction.Id.ToString(), new
        {
            transaction.Reference,
            transaction.Amount,
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            transaction.IsFlagged
        });

        return transaction;
    }

    // ===================================================================== rules

    private static void GuardAmount(decimal amount)
    {
        // The validator already checks this; the service checks again because it must be
        // safe no matter who calls it (another service, a background job, a test).
        if (amount <= 0) throw new BusinessRuleException("Amount must be greater than zero.");
        if (decimal.Round(amount, 2) != amount) throw new BusinessRuleException("Amount cannot have more than 2 decimal places.");
    }

    private async Task<Account> LoadOwnedAccountAsync(Caller caller, Guid accountId, CancellationToken ct)
    {
        // Tracked (no AsNoTracking): EF remembers the original xmin for the concurrency check.
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == accountId, ct);

        // Money can only be moved from/into your OWN account, admins included.
        // 404 rather than 403: don't reveal that someone else's account exists.
        if (account is null || account.IsSystemAccount || account.UserId != caller.UserId)
            throw new NotFoundException("Account not found.");
        return account;
    }

    private static void EnsureActive(Account account, string label)
    {
        if (account.Status == AccountStatus.Frozen)
            throw new BusinessRuleException($"{label} is frozen.");
    }

    private static void EnsureSufficientFunds(Account account, decimal amount)
    {
        if (account.Balance < amount)
            throw new BusinessRuleException("Insufficient funds.");
    }

    private async Task EnsureWithinDailyLimitAsync(Guid fromAccountId, decimal amount, CancellationToken ct)
    {
        var (dayStartUtc, dayEndUtc) = CurrentLimitDayUtc();

        var sentToday = await db.Transactions
            .Where(t => t.FromAccountId == fromAccountId
                        && t.Type == TransactionType.Transfer
                        && t.Status == TransactionStatus.Completed
                        && t.CreatedAt >= dayStartUtc && t.CreatedAt < dayEndUtc)
            .SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;

        // Race safety: two concurrent transfers from the same account both update that
        // account's row, so one hits a RowVersion conflict, retries, and re-runs this sum
        // (now including the other transfer).
        if (sentToday + amount > _options.DailyTransferLimit)
        {
            var remaining = Math.Max(0, _options.DailyTransferLimit - sentToday);
            throw new BusinessRuleException(
                $"Daily transfer limit of NGN {_options.DailyTransferLimit:N2} exceeded. Remaining today: NGN {remaining:N2}.");
        }
    }

    /// <summary>"Today" in the bank's time zone (Africa/Lagos), expressed as a UTC range for the query.</summary>
    private (DateTime StartUtc, DateTime EndUtc) CurrentLimitDayUtc()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(_options.LimitTimeZone);
        var localNow = TimeZoneInfo.ConvertTime(time.GetUtcNow(), tz);
        var localMidnight = new DateTimeOffset(localNow.Date, tz.GetUtcOffset(localNow.Date));
        var startUtc = localMidnight.UtcDateTime;
        return (startUtc, startUtc.AddDays(1));
    }

    // ===================================================================== helpers

    /// <summary>
    /// The cash account is touched by EVERY deposit and withdrawal, so optimistic locking on it
    /// would make unrelated customers conflict with each other. Instead we use an atomic
    /// in-database increment: PostgreSQL row-locks it until our transaction commits, which
    /// serializes the updates without conflicts. RETURNING gives us the new balance for the ledger.
    /// </summary>
    private async Task<decimal> AdjustCashBalanceAsync(decimal delta, CancellationToken ct)
    {
        var balances = await db.Database
            .SqlQuery<decimal>($"""
                UPDATE "Accounts" SET "Balance" = "Balance" + {delta}
                WHERE "Id" = {SystemAccounts.CashAccountId}
                RETURNING "Balance" AS "Value"
                """)
            .ToListAsync(ct);

        return balances.Count == 1
            ? balances[0]
            : throw new InvalidOperationException("System cash account is missing. Has the database been migrated?");
    }

    private async Task<MoneyMovementResult?> TryReplayAsync(Caller caller, string key, string requestHash, CancellationToken ct)
    {
        var existing = await db.Transactions.AsNoTracking()
            .Where(t => t.IdempotencyKey == key)
            .Select(t => new { t.Id, t.InitiatedByUserId, t.RequestHash })
            .SingleOrDefaultAsync(ct);

        if (existing is null) return null;

        // Same key but a different user or different body = client bug. Refuse rather than
        // returning someone else's result or silently ignoring the new request.
        if (existing.InitiatedByUserId != caller.UserId || existing.RequestHash != requestHash)
            throw new BusinessRuleException("This Idempotency-Key has already been used for a different request.");

        logger.LogInformation("Idempotent replay for transaction {TransactionId}", existing.Id);
        return new MoneyMovementResult(await BuildReceiptAsync(existing.Id, ct), IsReplay: true);
    }

    /// <summary>Rebuilt from the database (not from memory) so originals and replays are identical.</summary>
    private async Task<TransactionReceiptDto> BuildReceiptAsync(Guid transactionId, CancellationToken ct)
    {
        var dto = await db.Transactions.AsNoTracking()
            .Where(t => t.Id == transactionId)
            .Select(TransactionMappings.ToDtoExpression)
            .SingleAsync(ct);

        var raw = await db.Transactions.AsNoTracking()
            .Where(t => t.Id == transactionId)
            .Select(t => new { t.Type, t.FromAccountId, t.ToAccountId })
            .SingleAsync(ct);

        // The "customer side" of the movement: deposits credit the To account, the rest debit From.
        var accountId = raw.Type == TransactionType.Deposit ? raw.ToAccountId : raw.FromAccountId;

        var balanceAfter = await db.LedgerEntries.AsNoTracking()
            .Where(e => e.TransactionId == transactionId && e.AccountId == accountId)
            .Select(e => e.BalanceAfter)
            .SingleAsync(ct);

        return new TransactionReceiptDto(dto, accountId, balanceAfter);
    }

    private static bool IsConcurrencyConflict(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => true,
        // 40001 serialization_failure, 40P01 deadlock_detected: both safe to retry.
        PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected } => true,
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected } } => true,
        _ => false
    };

    private static bool IsIdempotencyKeyViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == "IX_Transactions_IdempotencyKey";

    private static string HashRequest(string operation, string target, decimal amount, string? narration)
    {
        var canonical = string.Join('|', operation, target,
            amount.ToString("F2", CultureInfo.InvariantCulture), narration ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string GenerateReference(DateTime nowUtc)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I confusion
        return $"TXN{nowUtc:yyyyMMdd}{RandomNumberGenerator.GetString(alphabet, 10)}";
    }

    private static string? Clean(string? narration) =>
        string.IsNullOrWhiteSpace(narration) ? null : narration.Trim();
}

public static class TransactionMappings
{
    public static readonly System.Linq.Expressions.Expression<Func<Transaction, TransactionDto>> ToDtoExpression =
        t => new TransactionDto(
            t.Id,
            t.Reference,
            t.Type.ToString(),
            t.Amount,
            t.FromAccount!.AccountNumber,
            t.ToAccount!.AccountNumber,
            t.Status.ToString(),
            t.Narration,
            t.IsFlagged,
            t.CreatedAt);
}
