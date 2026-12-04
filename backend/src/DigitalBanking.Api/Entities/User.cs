namespace DigitalBanking.Api.Entities;

public class User
{
    public Guid Id { get; set; }
    public required string FullName { get; set; }

    /// <summary>Always stored trimmed and lower-cased so the unique index is case-insensitive in practice.</summary>
    public required string Email { get; set; }

    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; } = UserRole.Customer;

    /// <summary>UTC. Npgsql maps DateTime (Kind=Utc) to PostgreSQL "timestamp with time zone".</summary>
    public DateTime CreatedAt { get; set; }
}
