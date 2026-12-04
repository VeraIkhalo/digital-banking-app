namespace DigitalBanking.Api.Auth;

/// <summary>Named authorization policies. Use as [Authorize(Policy = AuthPolicies.AdminOnly)].</summary>
public static class AuthPolicies
{
    public const string AdminOnly = "AdminOnly";
}
