namespace DigitalBanking.Api.Entities;

public static class AuditActions
{
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Register = "Register";
    public const string AccountOpened = "AccountOpened";
    public const string Deposit = "Deposit";
    public const string Withdrawal = "Withdrawal";
    public const string Transfer = "Transfer";
    public const string AccountFrozen = "AccountFrozen";
    public const string AccountUnfrozen = "AccountUnfrozen";
}

public class AuditLog
{
    public Guid Id { get; set; }

    public Guid? UserId { get; set; }

    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }

    public string? Details { get; set; }

    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
