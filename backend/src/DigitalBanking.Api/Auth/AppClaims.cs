using System.Security.Claims;
using DigitalBanking.Api.Common.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DigitalBanking.Api.Auth;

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
