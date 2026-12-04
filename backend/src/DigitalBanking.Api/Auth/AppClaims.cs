using System.Security.Claims;
using DigitalBanking.Api.Common.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DigitalBanking.Api.Auth;

/// <summary>
/// Claim names we put in the JWT. We use the short standard JWT names ("sub", "role")
/// and turn off ASP.NET's legacy claim-type mapping (MapInboundClaims = false in Program.cs),
/// so what you see in jwt.io is exactly what you read in code.
/// </summary>
public static class AppClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Name = JwtRegisteredClaimNames.Name;
    public const string Role = "role";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(AppClaims.UserId);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new UnauthorizedException("Invalid token: missing user id.");
    }
}
