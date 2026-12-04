using System.ComponentModel.DataAnnotations;

namespace DigitalBanking.Api.Auth;

/// <summary>Bound from the "Jwt" configuration section and validated at startup.</summary>
public class JwtSettings
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; init; } = string.Empty;
    [Required] public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 needs at least 256 bits (32 bytes) of key material.</summary>
    [Required, MinLength(32)] public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)] public int ExpiryMinutes { get; init; } = 30;
}
