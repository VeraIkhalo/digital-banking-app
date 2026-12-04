namespace DigitalBanking.Api.Entities;

public class User
{
    public Guid Id { get; set; }
    public required string FullName { get; set; }

    public required string Email { get; set; }

    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; } = UserRole.Customer;

    public DateTime CreatedAt { get; set; }
}
