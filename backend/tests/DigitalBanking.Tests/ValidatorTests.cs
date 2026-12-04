using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Validators;

namespace DigitalBanking.Tests;

/// <summary>Pure unit tests (no database): input validation that runs before any service code.</summary>
public class ValidatorTests
{
    private readonly TransferRequestValidator _validator = new();

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.001")]
    public void Transfer_amount_must_be_positive_with_at_most_two_decimals(string amount)
    {
        var result = _validator.Validate(new TransferRequest(Guid.NewGuid(), "2123456789", decimal.Parse(amount), null));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(TransferRequest.Amount));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901")]
    [InlineData("12345abcde")]
    [InlineData("")]
    public void Destination_must_be_a_10_digit_account_number(string accountNumber)
    {
        var result = _validator.Validate(new TransferRequest(Guid.NewGuid(), accountNumber, 10m, null));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(TransferRequest.ToAccountNumber));
    }

    [Fact]
    public void A_well_formed_transfer_is_valid()
    {
        var result = _validator.Validate(new TransferRequest(Guid.NewGuid(), "2123456789", 1500.50m, "Rent"));
        Assert.True(result.IsValid);
    }
}
