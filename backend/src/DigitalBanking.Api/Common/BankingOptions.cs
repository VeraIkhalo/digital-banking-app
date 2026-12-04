using System.ComponentModel.DataAnnotations;

namespace DigitalBanking.Api.Common;

/// <summary>Business limits, bound from the "Banking" config section so they can change without a code change.</summary>
public class BankingOptions
{
    public const string SectionName = "Banking";

    /// <summary>Max total of outgoing transfers per account per day (NGN).</summary>
    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal DailyTransferLimit { get; init; } = 500_000m;

    /// <summary>A single transfer strictly above this amount is flagged for admin review (NGN).</summary>
    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal FlagThreshold { get; init; } = 1_000_000m;

    /// <summary>IANA time zone that defines "a day" for the daily limit. Nigeria = Africa/Lagos (UTC+1).</summary>
    [Required]
    public string LimitTimeZone { get; init; } = "Africa/Lagos";
}

/// <summary>The bank's internal cash account, created by the initial migration (HasData).</summary>
public static class SystemAccounts
{
    public static readonly Guid CashAccountId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public const string CashAccountNumber = "1000000000";
}

/// <summary>Who is calling. Built from the JWT in the controller and passed to services explicitly.</summary>
public record Caller(Guid UserId, bool IsAdmin);
