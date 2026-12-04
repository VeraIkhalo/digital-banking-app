using System.ComponentModel.DataAnnotations;

namespace DigitalBanking.Api.Common;

public class BankingOptions
{
    public const string SectionName = "Banking";

    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal DailyTransferLimit { get; init; } = 500_000m;

    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal FlagThreshold { get; init; } = 1_000_000m;

    [Required]
    public string LimitTimeZone { get; init; } = "Africa/Lagos";
}

public static class SystemAccounts
{
    public static readonly Guid CashAccountId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public const string CashAccountNumber = "1000000000";
}

public record Caller(Guid UserId, bool IsAdmin);
