namespace DigitalBanking.Api.Entities;

public enum LedgerEntryType
{
    Debit = 0,   // money leaves the account (balance goes down)
    Credit = 1   // money enters the account (balance goes up)
}

/// <summary>
/// One side of a money movement. Every Transaction has exactly two entries (one Debit, one
/// Credit) for the same Amount, so the signed sum is always zero.
/// APPEND-ONLY: never updated or deleted. Enforced by AppDbContext.SaveChanges and a database trigger.
/// </summary>
public class LedgerEntry
{
    public Guid Id { get; set; }

    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }

    public Guid AccountId { get; set; }
    public Account? Account { get; set; }

    public LedgerEntryType EntryType { get; set; }

    /// <summary>Always positive; the direction is given by EntryType.</summary>
    public decimal Amount { get; set; }

    /// <summary>Account balance right after this entry: lets us print statements without re-summing.</summary>
    public decimal BalanceAfter { get; set; }

    public DateTime CreatedAt { get; set; }
}
