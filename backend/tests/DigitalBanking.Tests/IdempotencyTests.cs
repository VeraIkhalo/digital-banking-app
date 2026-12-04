using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Tests.Infrastructure;

namespace DigitalBanking.Tests;

/// <summary>Business rule 3: a repeated Idempotency-Key returns the original result and never moves money twice.</summary>
[Collection(DatabaseCollection.Name)]
public class IdempotencyTests(PostgresFixture fixture) : LedgerTestBase(fixture)
{
    [Fact]
    public async Task Same_key_twice_moves_money_once_and_returns_the_original_receipt()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var key = NewKey();

        var (ledger1, db1) = CreateLedger();
        await using var _1 = db1;
        var first = await ledger1.TransferAsync(owner, Transfer(from, to, 400m, "rent"), key, default);

        // A brand-new DbContext, like a retried HTTP request.
        var (ledger2, db2) = CreateLedger();
        await using var _2 = db2;
        var second = await ledger2.TransferAsync(owner, Transfer(from, to, 400m, "rent"), key, default);

        Assert.False(first.IsReplay);
        Assert.True(second.IsReplay);
        Assert.Equal(first.Receipt, second.Receipt);             // records compare by value
        Assert.Equal(600m, second.Receipt.BalanceAfter);
        Assert.Equal(600m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(400m, (await GetAccountAsync(to.Id)).Balance);
        Assert.Equal(2, await CountTransactionsAsync(from.Id));  // opening deposit + ONE transfer
    }

    [Fact]
    public async Task Replay_returns_original_result_even_after_balance_changed()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var key = NewKey();
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        var original = await ledger.TransferAsync(owner, Transfer(from, to, 100m), key, default);
        await ledger.TransferAsync(owner, Transfer(from, to, 50m), NewKey(), default);
        var replay = await ledger.TransferAsync(owner, Transfer(from, to, 100m), key, default);

        Assert.Equal(900m, replay.Receipt.BalanceAfter);   // the balance as of the ORIGINAL transfer
        Assert.Equal(original.Receipt, replay.Receipt);
        Assert.Equal(850m, (await GetAccountAsync(from.Id)).Balance);
    }

    [Fact]
    public async Task Same_key_with_a_different_amount_is_rejected()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var key = NewKey();
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await ledger.TransferAsync(owner, Transfer(from, to, 100m), key, default);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 999m), key, default));
        Assert.Equal(900m, (await GetAccountAsync(from.Id)).Balance);
    }

    [Fact]
    public async Task Another_users_key_is_never_replayed_to_them()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var key = NewKey();
        var (ledger, db) = CreateLedger();
        await using var _ = db;
        await ledger.TransferAsync(owner, Transfer(from, to, 100m), key, default);

        var stranger = await CreateCustomerAsync();
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ledger.TransferAsync(stranger, Transfer(from, to, 100m), key, default));
    }

    [Fact]
    public async Task Concurrent_requests_with_the_same_key_move_money_exactly_once()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 10_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var key = NewKey();

        // 5 identical requests at the same moment (e.g. a user double-clicking + network retries).
        var tasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            var (ledger, db) = CreateLedger();
            await using (db)
            {
                try { return await ledger.TransferAsync(owner, Transfer(from, to, 1_000m), key, default); }
                catch (ConflictException) { return null; } // acceptable: "still processing, retry"
            }
        });
        var results = await Task.WhenAll(tasks);

        Assert.Equal(9_000m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(1_000m, (await GetAccountAsync(to.Id)).Balance);
        var successful = results.Where(r => r is not null).ToList();
        Assert.NotEmpty(successful);
        Assert.Single(successful.Select(r => r!.Receipt.Transaction.Id).Distinct());
    }

    [Fact]
    public async Task Deposits_with_a_key_are_idempotent_too()
    {
        var owner = await CreateCustomerAsync();
        var account = await CreateAccountAsync(owner);
        var key = NewKey();
        var (ledger, db) = CreateLedger();
        await using var _ = db;

        await ledger.DepositAsync(owner, account.Id, new AmountRequest(250m, null), key, default);
        var replay = await ledger.DepositAsync(owner, account.Id, new AmountRequest(250m, null), key, default);

        Assert.True(replay.IsReplay);
        Assert.Equal(250m, (await GetAccountAsync(account.Id)).Balance);
    }
}
