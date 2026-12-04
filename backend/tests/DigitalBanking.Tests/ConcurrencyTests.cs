using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Services;
using DigitalBanking.Tests.Infrastructure;

namespace DigitalBanking.Tests;

/// <summary>Business rule 4: RowVersion prevents overspending; retry once on conflict, then fail cleanly.</summary>
[Collection(DatabaseCollection.Name)]
public class ConcurrencyTests(PostgresFixture fixture) : LedgerTestBase(fixture)
{
    [Fact]
    public async Task Retries_once_after_a_conflict_and_succeeds()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var interferer = new ConcurrentWriterInterceptor(Fixture.ConnectionString, from.Id, times: 1);
        var (ledger, db) = CreateLedger(interferer);
        await using var _ = db;

        var result = await ledger.TransferAsync(owner, Transfer(from, to, 100m), NewKey(), default);

        Assert.Equal(1, interferer.Interferences);                // first attempt was disturbed...
        Assert.Equal(900m, result.Receipt.BalanceAfter);          // ...the retry succeeded
        Assert.Equal(900m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(2, await CountTransactionsAsync(from.Id));   // deposit + exactly one transfer
    }

    [Fact]
    public async Task Fails_cleanly_with_a_conflict_when_the_retry_also_conflicts()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());
        var interferer = new ConcurrentWriterInterceptor(Fixture.ConnectionString, from.Id, times: int.MaxValue);
        var (ledger, db) = CreateLedger(interferer);
        await using var _ = db;

        await Assert.ThrowsAsync<ConflictException>(() =>
            ledger.TransferAsync(owner, Transfer(from, to, 100m), NewKey(), default));

        Assert.Equal(2, interferer.Interferences);                // exactly one retry, no more
        Assert.Equal(1_000m, (await GetAccountAsync(from.Id)).Balance);
        Assert.Equal(0m, (await GetAccountAsync(to.Id)).Balance);
    }

    [Fact]
    public async Task Simultaneous_transfers_can_never_overspend()
    {
        var owner = await CreateCustomerAsync();
        var from = await CreateAccountAsync(owner, 1_000m);
        var to = await CreateAccountAsync(await CreateCustomerAsync());

        // 10 parallel transfers of 300 each against a balance of 1,000: at most 3 can succeed.
        var tasks = Enumerable.Range(0, 10).Select(async _ =>
        {
            var (ledger, db) = CreateLedger();
            await using (db)
            {
                try
                {
                    await ledger.TransferAsync(owner, Transfer(from, to, 300m), NewKey(), default);
                    return true;
                }
                catch (Exception ex) when (ex is ConflictException or BusinessRuleException)
                {
                    return false;
                }
            }
        });
        var outcomes = await Task.WhenAll(tasks);
        var succeeded = outcomes.Count(ok => ok);

        var fromBalance = (await GetAccountAsync(from.Id)).Balance;
        var toBalance = (await GetAccountAsync(to.Id)).Balance;

        Assert.InRange(succeeded, 1, 3);
        Assert.True(fromBalance >= 0, "balance must never go negative");
        Assert.Equal(1_000m - succeeded * 300m, fromBalance);   // every success debited exactly once
        Assert.Equal(succeeded * 300m, toBalance);              // money is conserved
        Assert.Equal(1 + succeeded, await CountTransactionsAsync(from.Id));
    }

    [Fact]
    public async Task Parallel_deposits_from_many_customers_do_not_conflict_on_the_cash_account()
    {
        var customers = new List<(DigitalBanking.Api.Common.Caller Caller, Guid AccountId)>();
        for (var i = 0; i < 8; i++)
        {
            var c = await CreateCustomerAsync();
            customers.Add((c, (await CreateAccountAsync(c)).Id));
        }

        var tasks = customers.Select(async c =>
        {
            var (ledger, db) = CreateLedger();
            await using (db)
                await ledger.DepositAsync(c.Caller, c.AccountId, new(100m, null), null, default);
        });
        await Task.WhenAll(tasks); // must not throw: the cash account uses an atomic increment

        foreach (var c in customers)
            Assert.Equal(100m, (await GetAccountAsync(c.AccountId)).Balance);
    }
}
