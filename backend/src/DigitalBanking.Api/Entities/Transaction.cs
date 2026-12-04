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

/// <summary>The business event ("Ada sent Bola 5,000"). The money itself moves in LedgerEntries.</summary>
public class Transaction
{
    public Guid Id { get; set; }

    /// <summary>Human-friendly unique reference shown on receipts, e.g. TXN20261204A1B2C3D4E5.</summary>
    public required string Reference { get; set; }

    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }

    public Guid FromAccountId { get; set; }
    public Account? FromAccount { get; set; }

    public Guid ToAccountId { get; set; }
    public Account? ToAccount { get; set; }

    public TransactionStatus Status { get; set; }

    /// <summary>Client-supplied key (Idempotency-Key header). Unique; null when none was sent.</summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>SHA-256 of the request body, to detect a key being reused for a different request.</summary>
    public string? RequestHash { get; set; }

    /// <summary>The user who made the request. Idempotency keys are only replayed for the same user.</summary>
    public Guid InitiatedByUserId { get; set; }

    public string? Narration { get; set; }

    /// <summary>Set when a single transfer exceeds the review threshold.</summary>
    public bool IsFlagged { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<LedgerEntry> LedgerEntries { get; set; } = [];
}
