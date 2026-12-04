using DigitalBanking.Api.Common;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using DigitalBanking.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DigitalBanking.Tests.Infrastructure;

/// <summary>Helpers shared by the ledger/transfer tests: build services, create users and funded accounts.</summary>
public abstract class LedgerTestBase(PostgresFixture fixture)
{
    protected PostgresFixture Fixture { get; } = fixture;

    /// <summary>Controllable clock: 2026-12-04 10:00 UTC (11:00 in Lagos) unless a test moves it.</summary>
    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero));

    protected BankingOptions Options { get; set; } = new();

    protected (LedgerService Service, AppDbContext Db) CreateLedger(params IInterceptor[] interceptors)
    {
        var db = Fixture.CreateContext(interceptors);
        var audit = new AuditService(db, Clock, new HttpContextAccessor());
        var service = new LedgerService(db, audit, Clock,
            Microsoft.Extensions.Options.Options.Create(Options), NullLogger<LedgerService>.Instance);
        return (service, db);
    }

    protected async Task<Caller> CreateCustomerAsync()
    {
        await using var db = Fixture.CreateContext();
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = "Test Customer",
            Email = $"{Guid.NewGuid():N}@test.local",
            PasswordHash = "not-used-in-these-tests",
            Role = UserRole.Customer,
            CreatedAt = Clock.GetUtcNow().UtcDateTime
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new Caller(user.Id, IsAdmin: false);
    }

    /// <summary>Opens an account and funds it through a real deposit (so the ledger stays consistent).</summary>
    protected async Task<Account> CreateAccountAsync(Caller owner, decimal openingBalance = 0m,
        AccountStatus status = AccountStatus.Active)
    {
        Guid accountId;
        await using (var db = Fixture.CreateContext())
        {
            var account = new Account
            {
                Id = Guid.CreateVersion7(),
                UserId = owner.UserId,
                AccountNumber = "9" + Random.Shared.NextInt64(0, 999_999_999).ToString("D9"),
                Type = AccountType.Savings,
                CreatedAt = Clock.GetUtcNow().UtcDateTime
            };
            db.Accounts.Add(account);
            await db.SaveChangesAsync();
            accountId = account.Id;
        }

        if (openingBalance > 0)
        {
            var (ledger, ledgerDb) = CreateLedger();
            await using (ledgerDb)
                await ledger.DepositAsync(owner, accountId, new AmountRequest(openingBalance, "Opening balance"), null, default);
        }

        if (status != AccountStatus.Active)
            await SetStatusAsync(accountId, status);

        return await GetAccountAsync(accountId);
    }

    protected async Task SetStatusAsync(Guid accountId, AccountStatus status)
    {
        await using var db = Fixture.CreateContext();
        await db.Accounts.Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, status));
    }

    protected async Task<Account> GetAccountAsync(Guid accountId)
    {
        await using var db = Fixture.CreateContext();
        return await db.Accounts.AsNoTracking().SingleAsync(a => a.Id == accountId);
    }

    protected async Task<int> CountTransactionsAsync(Guid accountId)
    {
        await using var db = Fixture.CreateContext();
        return await db.Transactions.CountAsync(t => t.FromAccountId == accountId || t.ToAccountId == accountId);
    }

    protected TransferRequest Transfer(Account from, Account to, decimal amount, string? narration = null) =>
        new(from.Id, to.AccountNumber, amount, narration);

    protected static string NewKey() => Guid.NewGuid().ToString();
}
