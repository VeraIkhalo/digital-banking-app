using System.Security.Cryptography;
using DigitalBanking.Api.Common;
using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DigitalBanking.Api.Services;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> GetMyAccountsAsync(Caller caller, CancellationToken ct);
    Task<AccountDto> OpenAccountAsync(Caller caller, OpenAccountRequest request, CancellationToken ct);
    Task<AccountDto> GetAccountAsync(Caller caller, Guid accountId, CancellationToken ct);
    Task<PagedResult<StatementEntryDto>> GetTransactionsAsync(Caller caller, Guid accountId, TransactionHistoryQuery query, CancellationToken ct);
}

public class AccountService(AppDbContext db, IAuditService audit, TimeProvider time) : IAccountService
{
    private const int MaxAccountsPerUser = 5;

    public async Task<IReadOnlyList<AccountDto>> GetMyAccountsAsync(Caller caller, CancellationToken ct) =>
        await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == caller.UserId)
            .OrderBy(a => a.CreatedAt)
            .Select(AccountMappings.ToDtoExpression)
            .ToListAsync(ct);

    public async Task<AccountDto> OpenAccountAsync(Caller caller, OpenAccountRequest request, CancellationToken ct)
    {
        var count = await db.Accounts.CountAsync(a => a.UserId == caller.UserId, ct);
        if (count >= MaxAccountsPerUser)
            throw new BusinessRuleException($"You can have at most {MaxAccountsPerUser} accounts.");

        for (var attempt = 1; ; attempt++)
        {
            var account = new Account
            {
                Id = Guid.CreateVersion7(),
                UserId = caller.UserId,
                AccountNumber = GenerateAccountNumber(),
                Type = request.Type,
                Balance = 0m,
                Status = AccountStatus.Active,
                CreatedAt = time.GetUtcNow().UtcDateTime
            };
            db.Accounts.Add(account);
            audit.Add(caller.UserId, AuditActions.AccountOpened, nameof(Account), account.Id.ToString(),
                new { account.AccountNumber, Type = account.Type.ToString() });

            try
            {
                await db.SaveChangesAsync(ct);
                return account.ToDto();
            }
            catch (DbUpdateException ex) when (attempt < 5 &&
                ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    public async Task<AccountDto> GetAccountAsync(Caller caller, Guid accountId, CancellationToken ct)
    {
        var account = await FindAccessibleAccountAsync(caller, accountId, ct);
        return account.ToDto();
    }

    public async Task<PagedResult<StatementEntryDto>> GetTransactionsAsync(
        Caller caller, Guid accountId, TransactionHistoryQuery query, CancellationToken ct)
    {
        await FindAccessibleAccountAsync(caller, accountId, ct);

        var entries = db.LedgerEntries.AsNoTracking().Where(e => e.AccountId == accountId);

        if (query.From is { } from)
            entries = entries.Where(e => e.CreatedAt >= from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (query.To is { } to)
            entries = entries.Where(e => e.CreatedAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (query.Type is { } type)
            entries = entries.Where(e => e.Transaction!.Type == type);

        var total = await entries.CountAsync(ct);

        var items = await entries
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(e => new StatementEntryDto(
                e.TransactionId,
                e.Transaction!.Reference,
                e.Transaction.Type.ToString(),
                e.EntryType.ToString(),
                e.Amount,
                e.BalanceAfter,
                e.EntryType == LedgerEntryType.Debit
                    ? e.Transaction.ToAccount!.AccountNumber
                    : e.Transaction.FromAccount!.AccountNumber,
                e.Transaction.Narration,
                e.Transaction.IsFlagged,
                e.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<StatementEntryDto>(items, query.Page, query.PageSize, total);
    }

    private async Task<Account> FindAccessibleAccountAsync(Caller caller, Guid accountId, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null || (!caller.IsAdmin && account.UserId != caller.UserId))
            throw new NotFoundException("Account not found.");
        return account;
    }

    private static string GenerateAccountNumber() =>
        RandomNumberGenerator.GetInt32(2, 10).ToString()
        + RandomNumberGenerator.GetInt32(0, 1_000_000_000).ToString("D9");
}

public static class AccountMappings
{
    public static readonly System.Linq.Expressions.Expression<Func<Account, AccountDto>> ToDtoExpression =
        a => new AccountDto(a.Id, a.AccountNumber, a.Type.ToString(), a.Balance, a.Status.ToString(), a.CreatedAt);

    private static readonly Func<Account, AccountDto> Compiled = ToDtoExpression.Compile();

    public static AccountDto ToDto(this Account account) => Compiled(account);
}
