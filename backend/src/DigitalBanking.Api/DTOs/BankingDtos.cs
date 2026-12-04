using DigitalBanking.Api.Entities;

namespace DigitalBanking.Api.DTOs;

// ----- Common -----------------------------------------------------------------

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Bound from the query string: ?page=1&amp;pageSize=20</summary>
public class PagingQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

// ----- Accounts ---------------------------------------------------------------

public record OpenAccountRequest(AccountType Type);

public record AccountDto(
    Guid Id,
    string AccountNumber,
    string Type,
    decimal Balance,
    string Status,
    DateTime CreatedAt);

// ----- Money movement -----------------------------------------------------------

/// <summary>Body for deposit and withdrawal.</summary>
public record AmountRequest(decimal Amount, string? Narration);

public record TransferRequest(Guid FromAccountId, string ToAccountNumber, decimal Amount, string? Narration);

public record TransactionDto(
    Guid Id,
    string Reference,
    string Type,
    decimal Amount,
    string FromAccountNumber,
    string ToAccountNumber,
    string Status,
    string? Narration,
    bool IsFlagged,
    DateTime CreatedAt);

/// <summary>
/// What a deposit/withdrawal/transfer returns. BalanceAfter is the customer's account balance
/// right after the movement (taken from the ledger, so an idempotent replay returns the exact
/// same numbers as the original response).
/// </summary>
public record TransactionReceiptDto(TransactionDto Transaction, Guid AccountId, decimal BalanceAfter);

// ----- History ------------------------------------------------------------------

/// <summary>?from=2026-12-01&amp;to=2026-12-31&amp;type=Transfer&amp;page=1&amp;pageSize=20 (dates are UTC days, inclusive).</summary>
public class TransactionHistoryQuery : PagingQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public TransactionType? Type { get; init; }
}

/// <summary>One line of an account statement (one ledger entry seen from this account).</summary>
public record StatementEntryDto(
    Guid TransactionId,
    string Reference,
    string Type,
    string EntryType,
    decimal Amount,
    decimal BalanceAfter,
    string CounterpartyAccountNumber,
    string? Narration,
    bool IsFlagged,
    DateTime CreatedAt);

// ----- Admin ----------------------------------------------------------------------

public record AdminUserDto(Guid Id, string FullName, string Email, string Role, int AccountCount, DateTime CreatedAt);

public record AdminAccountDto(
    Guid Id,
    string AccountNumber,
    string Type,
    decimal Balance,
    string Status,
    bool IsSystemAccount,
    Guid? OwnerId,
    string? OwnerName,
    string? OwnerEmail,
    DateTime CreatedAt);

public class AdminAccountQuery : PagingQuery
{
    public AccountStatus? Status { get; init; }
    /// <summary>Matches account number, owner name or owner email.</summary>
    public string? Search { get; init; }
}

public record UpdateAccountStatusRequest(AccountStatus Status, string Reason);

public record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityType,
    string? EntityId,
    string? Details,
    string? IpAddress,
    DateTime CreatedAt);

public class AuditLogQuery : PagingQuery
{
    public Guid? UserId { get; init; }
    public string? Action { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}
