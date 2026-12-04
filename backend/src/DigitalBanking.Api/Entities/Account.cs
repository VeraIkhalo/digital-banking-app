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

    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public required string AccountNumber { get; set; }

    public AccountType Type { get; set; }

    public decimal Balance { get; set; }

    public AccountStatus Status { get; set; } = AccountStatus.Active;

    public bool IsSystemAccount { get; set; }

    public uint RowVersion { get; set; }

    public DateTime CreatedAt { get; set; }
}
