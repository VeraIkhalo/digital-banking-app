using DigitalBanking.Api.Entities;

namespace DigitalBanking.Api.DTOs;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class PagingQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public record OpenAccountRequest(AccountType Type);

public record AccountDto(
    Guid Id,
    string AccountNumber,
    string Type,
    decimal Balance,
    string Status,
    DateTime CreatedAt);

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

public record TransactionReceiptDto(TransactionDto Transaction, Guid AccountId, decimal BalanceAfter);

public class TransactionHistoryQuery : PagingQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public TransactionType? Type { get; init; }
}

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
