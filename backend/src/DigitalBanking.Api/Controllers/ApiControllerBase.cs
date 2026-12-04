using DigitalBanking.Api.Auth;
using DigitalBanking.Api.Common;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Entities;
using DigitalBanking.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBanking.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    /// <summary>The authenticated user, read from the JWT claims.</summary>
    protected Caller Caller => new(User.GetUserId(), User.IsInRole(nameof(UserRole.Admin)));

    /// <summary>201 for a new movement. A replay returns the same status and body, plus a marker header.</summary>
    protected ActionResult<TransactionReceiptDto> MoneyMovementResponse(MoneyMovementResult result)
    {
        if (result.IsReplay) Response.Headers[ReplayedHeader] = "true";
        return StatusCode(StatusCodes.Status201Created, result.Receipt);
    }
}
