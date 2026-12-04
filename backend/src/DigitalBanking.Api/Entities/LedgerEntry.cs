namespace DigitalBanking.Api.Entities;

public enum LedgerEntryType
{
    Debit = 0,
    Credit = 1
}

public class LedgerEntry
{
    public Guid Id { get; set; }

    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }

    public Guid AccountId { get; set; }
    public Account? Account { get; set; }

    public LedgerEntryType EntryType { get; set; }

    public decimal Amount { get; set; }

    public decimal BalanceAfter { get; set; }

    public DateTime CreatedAt { get; set; }
}
