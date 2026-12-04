namespace DigitalBanking.Api.Entities;

public enum AccountType
{
    Savings = 0,
    Current = 1
}

public enum AccountStatus
{
    Active = 0,
    Frozen = 1
}

public class Account
{
    public Guid Id { get; set; }

    /// <summary>Owner. Null only for the bank's internal system (cash) account.</summary>
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    /// <summary>10 digits, unique. A string, not a number: leading zeros and no arithmetic.</summary>
    public required string AccountNumber { get; set; }

    public AccountType Type { get; set; }

    /// <summary>numeric(18,2). Only ever changed by LedgerService, together with a ledger entry.</summary>
    public decimal Balance { get; set; }

    public AccountStatus Status { get; set; } = AccountStatus.Active;

    /// <summary>
    /// True for the bank's own "Cash" account: the other side of deposits and withdrawals
    /// in the double-entry ledger. It may go negative (it mirrors money held by customers).
    /// </summary>
    public bool IsSystemAccount { get; set; }

    /// <summary>
    /// Optimistic concurrency token. Mapped to PostgreSQL's built-in "xmin" system column,
    /// which changes automatically every time the row is updated. EF adds
    /// "WHERE xmin = @original" to every UPDATE; 0 rows affected => DbUpdateConcurrencyException.
    /// </summary>
    public uint RowVersion { get; set; }

    public DateTime CreatedAt { get; set; }
}
