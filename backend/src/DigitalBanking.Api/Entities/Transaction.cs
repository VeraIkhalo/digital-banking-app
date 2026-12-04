namespace DigitalBanking.Api.Entities;

public enum TransactionType
{
    Deposit = 0,
    Withdrawal = 1,
    Transfer = 2
}

public enum TransactionStatus
{
    Pending = 0,
    Completed = 1,
    Failed = 2
}

public class Transaction
{
    public Guid Id { get; set; }

    public required string Reference { get; set; }

    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }

    public Guid FromAccountId { get; set; }
    public Account? FromAccount { get; set; }

    public Guid ToAccountId { get; set; }
    public Account? ToAccount { get; set; }

    public TransactionStatus Status { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? RequestHash { get; set; }

    public Guid InitiatedByUserId { get; set; }

    public string? Narration { get; set; }

    public bool IsFlagged { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<LedgerEntry> LedgerEntries { get; set; } = [];
}
