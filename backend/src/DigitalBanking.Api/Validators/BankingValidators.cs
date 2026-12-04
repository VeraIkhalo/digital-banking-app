using DigitalBanking.Api.DTOs;
using FluentValidation;

namespace DigitalBanking.Api.Validators;

/// <summary>Reusable rule: a positive money amount with at most 2 decimal places.</summary>
public static class MoneyRules
{
    public static IRuleBuilderOptions<T, decimal> ValidMoneyAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0).WithMessage("Amount must be greater than zero.")
            .LessThanOrEqualTo(1_000_000_000m).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Amount cannot have more than 2 decimal places.");
}

public class OpenAccountRequestValidator : AbstractValidator<OpenAccountRequest>
{
    public OpenAccountRequestValidator() => RuleFor(x => x.Type).IsInEnum();
}

public class AmountRequestValidator : AbstractValidator<AmountRequest>
{
    public AmountRequestValidator()
    {
        RuleFor(x => x.Amount).ValidMoneyAmount();
        RuleFor(x => x.Narration).MaximumLength(200);
    }
}

public class TransferRequestValidator : AbstractValidator<TransferRequest>
{
    public TransferRequestValidator()
    {
        RuleFor(x => x.FromAccountId).NotEmpty();
        RuleFor(x => x.ToAccountNumber).NotEmpty().Matches("^[0-9]{10}$").WithMessage("Account number must be exactly 10 digits.");
        RuleFor(x => x.Amount).ValidMoneyAmount();
        RuleFor(x => x.Narration).MaximumLength(200);
    }
}

public class PagingQueryValidator<T> : AbstractValidator<T> where T : PagingQuery
{
    public PagingQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class PagingQueryValidator : PagingQueryValidator<PagingQuery>;

public class TransactionHistoryQueryValidator : PagingQueryValidator<TransactionHistoryQuery>
{
    public TransactionHistoryQueryValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithName("From").WithMessage("'From' must be on or before 'To'.");
    }
}

public class AdminAccountQueryValidator : PagingQueryValidator<AdminAccountQuery>
{
    public AdminAccountQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public class AuditLogQueryValidator : PagingQueryValidator<AuditLogQuery>
{
    public AuditLogQueryValidator()
    {
        RuleFor(x => x.Action).MaximumLength(50);
        RuleFor(x => x).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithName("From").WithMessage("'From' must be on or before 'To'.");
    }
}

public class UpdateAccountStatusRequestValidator : AbstractValidator<UpdateAccountStatusRequest>
{
    public UpdateAccountStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
