using DigitalBanking.Api.Common;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using DigitalBanking.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DigitalBanking.Tests;

[Collection(DatabaseCollection.Name)]
public class AtomicityAndLedgerTests(PostgresFixture fixture) : LedgerTestBase(fixture)
{
    [Fact]
    public async Task Transfer_writes_one_transaction_two_balanced_ledger_entries_and_an_audit_log()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var result = await ledger.TransferAsync(owner, Transfer(from, to, 250.50m, "school fees"), NewKey(), default);
        var txId = result.Receipt.Transaction.Id;

        await using var check = Fixture.CreateContext();
        var entries = await check.LedgerEntries.Where(e => e.TransactionId == txId).ToListAsync();

        Assert.Equal(2, entries.Count);
        var debit = Assert.Single(entries, e => e.EntryType == LedgerEntryType.Debit);
        var credit = Assert.Single(entries, e => e.EntryType == LedgerEntryType.Credit);
        Assert.Equal(from.Id, debit.AccountId);
        Assert.Equal(to.Id, credit.AccountId);
        Assert.Equal(0m, credit.Amount - debit.Amount);
        Assert.Equal(749.50m, debit.BalanceAfter);
        Assert.Equal(250.50m, credit.BalanceAfter);

        Assert.True(await check.AuditLogs.AnyAsync(a =>
            a.Action == AuditActions.Transfer && a.EntityId == txId.ToString() && a.UserId == owner.UserId));
    }

    [Fact]
    public async Task Deposit_and_withdrawal_use_the_system_cash_account_as_the_other_side()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var deposit = await ledger.DepositAsync(owner, account.Id, new AmountRequest(500m, null), null, default);
        var withdrawal = await ledger.WithdrawAsync(owner, account.Id, new AmountRequest(200m, null), null, default);

        await using var check = Fixture.CreateContext();
        var depositEntries = await check.LedgerEntries.Where(e => e.TransactionId == deposit.Receipt.Transaction.Id).ToListAsync();
        var withdrawalEntries = await check.LedgerEntries.Where(e => e.TransactionId == withdrawal.Receipt.Transaction.Id).ToListAsync();

        Assert.Contains(depositEntries, e => e.AccountId == SystemAccounts.CashAccountId && e.EntryType == LedgerEntryType.Debit);
        Assert.Contains(depositEntries, e => e.AccountId == account.Id && e.EntryType == LedgerEntryType.Credit);
        Assert.Contains(withdrawalEntries, e => e.AccountId == account.Id && e.EntryType == LedgerEntryType.Debit);
        Assert.Contains(withdrawalEntries, e => e.AccountId == SystemAccounts.CashAccountId && e.EntryType == LedgerEntryType.Credit);
        Assert.Equal(300m, (await GetAccountAsync(account.Id)).Balance);
    }

    [Fact]
    public async Task Whole_ledger_balances_to_zero_and_matches_account_balances()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 5_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;
        await ledger.TransferAsync(owner, Transfer(from, to, 1_234.56m), NewKey(), default);
        await ledger.WithdrawAsync(owner, from.Id, new AmountRequest(100m, null), null, default);

        await using var check = Fixture.CreateContext();

        var net = await check.LedgerEntries.SumAsync(e => e.EntryType == LedgerEntryType.Credit ? e.Amount : -e.Amount);
        Assert.Equal(0m, net);

        var mismatches = await check.Accounts
            .Select(a => new
            {
                a.Balance,
                FromLedger = check.LedgerEntries.Where(e => e.AccountId == a.Id)
                    .Sum(e => e.EntryType == LedgerEntryType.Credit ? e.Amount : -e.Amount)
            })
            .Where(x => x.Balance != x.FromLedger)
            .CountAsync();
        Assert.Equal(0, mismatches);

        Assert.Equal(0m, await check.Accounts.SumAsync(a => a.Balance));
    }

    [Fact]
    public async Task Failure_during_transfer_rolls_back_everything()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger(new FailOnSaveInterceptor());
        await using var _ = db;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 300m), NewKey(), default));

        Assert.Equal(1_000m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(0m, (await GetAccountAsync(to.Id)).Balance);
        Assert.Equal(0, await CountTransactionsAsync(to.Id));
    }

    [Fact]
    public async Task Failure_during_deposit_also_rolls_back_the_cash_account_update()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner);
        var cashBefore = (await GetAccountAsync(SystemAccounts.CashAccountId)).Balance;

        var (ledger, db) = CreateLedger(new FailOnSaveInterceptor());
        await using var _ = db;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ledger.DepositAsync(owner, account.Id, new AmountRequest(700m, null), null, default));

        Assert.Equal(cashBefore, (await GetAccountAsync(SystemAccounts.CashAccountId)).Balance);
        Assert.Equal(0m, (await GetAccountAsync(account.Id)).Balance);
    }

    [Fact]
    public async Task Ledger_entries_cannot_be_modified_through_EF_or_raw_SQL()
    {
        var owner = await CreateCustomerAsync();
        await CreateAccountAsync(owner, 100m);

        await using var db = Fixture.CreateContext();
        var entry = await db.LedgerEntries.FirstAsync();

        entry.Amount = 1_000_000m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE "LedgerEntries" SET "Amount" = 1 WHERE "Id" = {0}""", entry.Id));
        Assert.Contains("append-only", ex.MessageText);
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""DELETE FROM "LedgerEntries" WHERE "Id" = {0}""", entry.Id));
    }

    [Fact]
    public async Task Database_check_constraint_blocks_negative_customer_balances()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner, 50m);

        await using var db = Fixture.CreateContext();
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Accounts.Where(a => a.Id == account.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, -1m)));
    }
}
