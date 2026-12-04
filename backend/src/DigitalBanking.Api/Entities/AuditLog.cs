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

/// <summary>Who did what, to which entity, from where. Append-only, like the ledger.</summary>
public class AuditLog
{
    public Guid Id { get; set; }

    /// <summary>Null when the actor is unknown (e.g. a failed login with an unregistered email).</summary>
    public Guid? UserId { get; set; }

    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }

    /// <summary>Free-form JSON with action-specific details.</summary>
    public string? Details { get; set; }

    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
