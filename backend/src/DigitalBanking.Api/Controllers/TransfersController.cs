using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBanking.Api.Controllers;

[Route("api/transfers")]
public class TransfersController(ILedgerService ledger) : ApiControllerBase
{
    /// <summary>
    /// Transfer money from one of your accounts to any active account by account number.
    /// Requires an Idempotency-Key header (e.g. a UUID generated once per transfer attempt by the client).
    /// Re-sending the same key returns the original result without moving money again.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<TransactionReceiptDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TransactionReceiptDto>> Create(
        TransferRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [IdempotencyKeyHeader] = ["The Idempotency-Key header is required for transfers."]
            }));
        if (idempotencyKey.Length > 100)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [IdempotencyKeyHeader] = ["The Idempotency-Key header must be at most 100 characters."]
            }));

        return MoneyMovementResponse(await ledger.TransferAsync(Caller, request, idempotencyKey, ct));
    }
}
