using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBanking.Api.Controllers;

/// <summary>
/// Customer account operations. Authentication is required by the global fallback policy;
/// ownership is checked in the services for every route.
/// </summary>
[Route("api/accounts")]
public class AccountsController(IAccountService accounts, ILedgerService ledger) : ApiControllerBase
{
    /// <summary>List the caller's own accounts.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AccountDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> GetMine(CancellationToken ct)
        => Ok(await accounts.GetMyAccountsAsync(Caller, ct));

    /// <summary>Open a new Savings or Current account (starts at 0.00).</summary>
    [HttpPost]
    [ProducesResponseType<AccountDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AccountDto>> Open(OpenAccountRequest request, CancellationToken ct)
    {
        var account = await accounts.OpenAccountAsync(Caller, request, ct);
        return CreatedAtAction(nameof(GetById), new { id = account.Id }, account);
    }

    /// <summary>Account details (own account; admins can view any).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await accounts.GetAccountAsync(Caller, id, ct));

    /// <summary>Deposit cash into your account. Optional Idempotency-Key header makes retries safe.</summary>
    [HttpPost("{id:guid}/deposit")]
    [ProducesResponseType<TransactionReceiptDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionReceiptDto>> Deposit(
        Guid id, AmountRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken ct)
        => MoneyMovementResponse(await ledger.DepositAsync(Caller, id, request, idempotencyKey, ct));

    /// <summary>Withdraw cash from your account. Optional Idempotency-Key header makes retries safe.</summary>
    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransactionReceiptDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionReceiptDto>> Withdraw(
        Guid id, AmountRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken ct)
        => MoneyMovementResponse(await ledger.WithdrawAsync(Caller, id, request, idempotencyKey, ct));

    /// <summary>Statement for an account: filter by UTC date range and type, newest first, paged.</summary>
    [HttpGet("{id:guid}/transactions")]
    [ProducesResponseType<PagedResult<StatementEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<StatementEntryDto>>> GetTransactions(
        Guid id, [FromQuery] TransactionHistoryQuery query, CancellationToken ct)
        => Ok(await accounts.GetTransactionsAsync(Caller, id, query, ct));
}
