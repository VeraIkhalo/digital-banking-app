using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Entities;
using DigitalBanking.Tests.Infrastructure;

namespace DigitalBanking.Tests;

/// <summary>Business rule 5: amount > 0, no overdraft, frozen accounts, same account, ownership, daily limit, flagging.</summary>
[Collection(DatabaseCollection.Name)]
public class TransferValidationRulesTests(PostgresFixture fixture) : LedgerTestBase(fixture)
{
    [Theory]
    [InlineData("0")]
    [InlineData("-50")]
    [InlineData("10.555")]
    public async Task Rejects_non_positive_or_sub_kobo_amounts(string amountText)
    {
        var amount = decimal.Parse(amountText, System.Globalization.CultureInfo.InvariantCulture);
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, amount), NewKey(), default));

        Assert.Equal(1_000m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(0m, (await GetAccountAsync(to.Id)).Balance);
    }

    [Fact]
    public async Task Rejects_overdraft_and_changes_nothing()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 100m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 100.01m), NewKey(), default));

        Assert.Equal("Insufficient funds.", ex.Message);
        Assert.Equal(100m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(1, await CountTransactionsAsync(from.Id)); // only the opening deposit
    }

    [Fact]
    public async Task Allows_transferring_the_exact_balance()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 250m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await ledger.TransferAsync(owner, Transfer(from, to, 250m), NewKey(), default);

        Assert.Equal(0m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(250m, (await GetAccountAsync(to.Id)).Balance);
    }

    [Fact]
    public async Task Rejects_transfer_from_frozen_account()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m, AccountStatus.Frozen);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 10m), NewKey(), default));
        Assert.Equal("Source account is frozen.", ex.Message);
    }

    [Fact]
    public async Task Rejects_transfer_to_frozen_account()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync(), status: AccountStatus.Frozen);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 10m), NewKey(), default));
        Assert.Equal("Destination account is frozen.", ex.Message);
        Assert.Equal(1_000m, (await GetAccountAsync(from.Id)).Balance);
    }

    [Fact]
    public async Task Rejects_transfer_to_the_same_account()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner, 1_000m);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(account, account, 10m), NewKey(), default));
    }

    [Fact]
    public async Task Rejects_transfer_from_an_account_the_caller_does_not_own()
    {
        var victim = await CreateCustomerAsync();
        var victimAccount = await CreateAccountAsync(victim, 1_000m);
        var attacker = await CreateCustomerAsync();
        var attackerAccount = await CreateAccountAsync(attacker);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ledger.TransferAsync(attacker, Transfer(victimAccount, attackerAccount, 500m), NewKey(), default));
        Assert.Equal(1_000m, (await GetAccountAsync(victimAccount.Id)).Balance);
    }

    [Fact]
    public async Task Rejects_unknown_destination_and_the_system_cash_account()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await Assert.ThrowsAsync<NotFoundException>(() => ledger.TransferAsync(owner,
            new(from.Id, "9999999999", 10m, null), NewKey(), default));
        await Assert.ThrowsAsync<NotFoundException>(() => ledger.TransferAsync(owner,
            new(from.Id, DigitalBanking.Api.Common.SystemAccounts.CashAccountNumber, 10m, null), NewKey(), default));
    }

    [Fact]
    public async Task Enforces_daily_limit_of_500k_per_account()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 900_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await ledger.TransferAsync(owner, Transfer(from, to, 300_000m), NewKey(), default);
        await ledger.TransferAsync(owner, Transfer(from, to, 200_000m), NewKey(), default); // exactly at the limit

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 0.01m), NewKey(), default));
        Assert.Contains("Daily transfer limit", ex.Message);
        Assert.Equal(400_000m, (await GetAccountAsync(from.Id)).Balance);
    }

    [Fact]
    public async Task Daily_limit_resets_at_midnight_Lagos_time_not_UTC()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 900_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());

        // 22:30 UTC = 23:30 in Lagos (UTC+1): still "today".
        Clock.SetUtcNow(new DateTimeOffset(2026, 12, 4, 22, 30, 0, TimeSpan.Zero));
        var (ledger, db) = CreateLedger();
        await using var _ = db;
        await ledger.TransferAsync(owner, Transfer(from, to, 500_000m), NewKey(), default);

        // 23:10 UTC = 00:10 in Lagos on Dec 5: a new banking day, even though UTC is still Dec 4.
        Clock.SetUtcNow(new DateTimeOffset(2026, 12, 4, 23, 10, 0, TimeSpan.Zero));
        await ledger.TransferAsync(owner, Transfer(from, to, 100_000m), NewKey(), default);

        Assert.Equal(300_000m, (await GetAccountAsync(from.Id)).Balance);
    }

    [Fact]
    public async Task Deposits_and_incoming_transfers_do_not_count_towards_the_daily_limit()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner, 600_000m); // a 600k deposit today
        var other = await CreateCustomerAsync();
        var otherAccount = await CreateAccountAsync(other, 400_000m);
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await ledger.TransferAsync(other, Transfer(otherAccount, account, 400_000m), NewKey(), default);
        await ledger.TransferAsync(owner, Transfer(account, otherAccount, 500_000m), NewKey(), default);

        Assert.Equal(500_000m, (await GetAccountAsync(account.Id)).Balance);
    }

    [Fact]
    public async Task Flags_single_transfers_strictly_above_one_million()
    {
        // The default daily limit (500k) makes a >1M transfer impossible, so raise it for this test.
        Options = new() { DailyTransferLimit = 10_000_000m, FlagThreshold = 1_000_000m };

        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 3_000_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var atThreshold = await ledger.TransferAsync(owner, Transfer(from, to, 1_000_000m), NewKey(), default);
        var aboveThreshold = await ledger.TransferAsync(owner, Transfer(from, to, 1_000_000.01m), NewKey(), default);

        Assert.False(atThreshold.Receipt.Transaction.IsFlagged);
        Assert.True(aboveThreshold.Receipt.Transaction.IsFlagged);
    }
}
