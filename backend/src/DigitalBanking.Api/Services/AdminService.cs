using DigitalBanking.Api.Common;
using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace DigitalBanking.Api.Services;

public interface IAdminService
{
    Task<PagedResult<AdminUserDto>> GetUsersAsync(PagingQuery query, CancellationToken ct);
    Task<PagedResult<AdminAccountDto>> GetAccountsAsync(AdminAccountQuery query, CancellationToken ct);
    Task<AdminAccountDto> UpdateAccountStatusAsync(Caller admin, Guid accountId, UpdateAccountStatusRequest request, CancellationToken ct);
    Task<PagedResult<TransactionDto>> GetFlaggedTransactionsAsync(PagingQuery query, CancellationToken ct);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery query, CancellationToken ct);
}

public class AdminService(AppDbContext db, IAuditService audit) : IAdminService
{
    public async Task<PagedResult<AdminUserDto>> GetUsersAsync(PagingQuery query, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking();
        var total = await users.CountAsync(ct);
        var items = await users
            .OrderByDescending(u => u.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(u => new AdminUserDto(
                u.Id, u.FullName, u.Email, u.Role.ToString(),
                db.Accounts.Count(a => a.UserId == u.Id),   // becomes a correlated sub-query in SQL
                u.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<AdminUserDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<PagedResult<AdminAccountDto>> GetAccountsAsync(AdminAccountQuery query, CancellationToken ct)
    {
        var accounts = db.Accounts.AsNoTracking();

        if (query.Status is { } status)
            accounts = accounts.Where(a => a.Status == status);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = $"%{query.Search.Trim()}%";
            accounts = accounts.Where(a =>
                EF.Functions.ILike(a.AccountNumber, term) ||
                (a.User != null && (EF.Functions.ILike(a.User.FullName, term) || EF.Functions.ILike(a.User.Email, term))));
        }

        var total = await accounts.CountAsync(ct);
        var items = await accounts
            .OrderByDescending(a => a.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(ToAdminDto)
            .ToListAsync(ct);
        return new PagedResult<AdminAccountDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<AdminAccountDto> UpdateAccountStatusAsync(
        Caller admin, Guid accountId, UpdateAccountStatusRequest request, CancellationToken ct)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == accountId, ct)
                      ?? throw new NotFoundException("Account not found.");

        if (account.IsSystemAccount)
            throw new BusinessRuleException("System accounts cannot be frozen or unfrozen.");

        if (account.Status == request.Status)
            throw new BusinessRuleException($"Account is already {request.Status}.");

        var previous = account.Status;
        account.Status = request.Status;

        audit.Add(admin.UserId,
            request.Status == AccountStatus.Frozen ? AuditActions.AccountFrozen : AuditActions.AccountUnfrozen,
            nameof(Account), account.Id.ToString(),
            new { account.AccountNumber, From = previous.ToString(), To = request.Status.ToString(), Reason = request.Reason.Trim() });

        // Status change and audit entry are saved together. If a transfer touched this account
        // in the meantime, RowVersion raises DbUpdateConcurrencyException -> 409, admin retries.
        await db.SaveChangesAsync(ct);

        return await db.Accounts.AsNoTracking().Where(a => a.Id == accountId).Select(ToAdminDto).SingleAsync(ct);
    }

    public async Task<PagedResult<TransactionDto>> GetFlaggedTransactionsAsync(PagingQuery query, CancellationToken ct)
    {
        var flagged = db.Transactions.AsNoTracking().Where(t => t.IsFlagged);
        var total = await flagged.CountAsync(ct);
        var items = await flagged
            .OrderByDescending(t => t.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(TransactionMappings.ToDtoExpression)
            .ToListAsync(ct);
        return new PagedResult<TransactionDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery query, CancellationToken ct)
    {
        var logs = db.AuditLogs.AsNoTracking();

        if (query.UserId is { } userId) logs = logs.Where(l => l.UserId == userId);
        if (!string.IsNullOrWhiteSpace(query.Action)) logs = logs.Where(l => l.Action == query.Action);
        if (query.From is { } from)
            logs = logs.Where(l => l.CreatedAt >= from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (query.To is { } to)
            logs = logs.Where(l => l.CreatedAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        var total = await logs.CountAsync(ct);

        // Left join to Users for a readable email (AuditLog has no navigation property on purpose:
        // the audit trail must survive even if the user row changes).
        var items = await logs
            .OrderByDescending(l => l.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(l => new AuditLogDto(
                l.Id, l.UserId,
                db.Users.Where(u => u.Id == l.UserId).Select(u => u.Email).FirstOrDefault(),
                l.Action, l.EntityType, l.EntityId, l.Details, l.IpAddress, l.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(items, query.Page, query.PageSize, total);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Account, AdminAccountDto>> ToAdminDto =
        a => new AdminAccountDto(
            a.Id, a.AccountNumber, a.Type.ToString(), a.Balance, a.Status.ToString(), a.IsSystemAccount,
            a.UserId,
            a.User != null ? a.User.FullName : null,
            a.User != null ? a.User.Email : null,
            a.CreatedAt);
}
