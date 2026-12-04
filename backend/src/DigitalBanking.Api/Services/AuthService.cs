using DigitalBanking.Api.Auth;
using DigitalBanking.Api.Common.Exceptions;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.DTOs.Auth;
using DigitalBanking.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DigitalBanking.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct);
}

public class AuthService(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    ITokenService tokenService,
    IAuditService audit,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // One message for "no such user" and "wrong password" so attackers can't
    // discover which emails are registered (user enumeration).
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("An account with this email already exists.");

        var user = new User
        {
            Id = Guid.CreateVersion7(),            // time-ordered GUID: friendlier to B-tree indexes
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = string.Empty,           // set below (the hasher takes the user as input)
            Role = UserRole.Customer,              // public sign-up can NEVER create an Admin
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        audit.Add(user.Id, AuditActions.Register, nameof(User), user.Id.ToString());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two simultaneous registrations with the same email both passed the AnyAsync
            // check above; the unique index is the real guarantee.
            throw new ConflictException("An account with this email already exists.");
        }

        logger.LogInformation("User {UserId} registered", user.Id);
        return BuildAuthResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        if (user is null)
        {
            // Still run a hash verification so the response time for an unknown email
            // matches a known one (prevents timing-based user enumeration).
            passwordHasher.VerifyHashedPassword(DummyUser, DummyHash.Value, request.Password);
            logger.LogWarning("Failed login for unknown email");
            await audit.LogAsync(null, AuditActions.LoginFailed, nameof(User), null,
                new { Reason = "UnknownEmail" }, ct);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login for user {UserId}", user.Id);
            await audit.LogAsync(user.Id, AuditActions.LoginFailed, nameof(User), user.Id.ToString(),
                new { Reason = "WrongPassword" }, ct);
            throw new UnauthorizedException(InvalidCredentialsMessage);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Hash was made with older/weaker settings: upgrade it transparently.
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        // Saves the audit entry (and the upgraded hash, if any) in one SaveChanges.
        await audit.LogAsync(user.Id, AuditActions.Login, nameof(User), user.Id.ToString(), null, ct);

        logger.LogInformation("User {UserId} logged in", user.Id);
        return BuildAuthResponse(user);
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User not found.");
        return user.ToDto();
    }

    private AuthResponse BuildAuthResponse(User user)
    {
        var (token, expiresAt) = tokenService.CreateAccessToken(user);
        return new AuthResponse(token, "Bearer", expiresAt, user.ToDto());
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static readonly User DummyUser = new()
    {
        FullName = "dummy", Email = "dummy@invalid", PasswordHash = string.Empty
    };

    private static readonly Lazy<string> DummyHash =
        new(() => new PasswordHasher<User>().HashPassword(DummyUser, Guid.NewGuid().ToString()));
}

public static class UserMappings
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.FullName, user.Email, user.Role.ToString(), user.CreatedAt);
}
