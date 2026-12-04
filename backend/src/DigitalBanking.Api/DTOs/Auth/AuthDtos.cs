namespace DigitalBanking.Api.DTOs.Auth;

// Records = immutable data carriers with value equality. Think `type RegisterRequest = {...}`
// in TypeScript, except they also exist at runtime and are deserialized from JSON.

public record RegisterRequest(string FullName, string Email, string Password);

public record LoginRequest(string Email, string Password);

public record UserDto(Guid Id, string FullName, string Email, string Role, DateTime CreatedAt);

public record AuthResponse(string AccessToken, string TokenType, DateTime ExpiresAt, UserDto User);
