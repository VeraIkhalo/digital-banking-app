using DigitalBanking.Api.Auth;
using DigitalBanking.Api.DTOs;
using DigitalBanking.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBanking.Api.Controllers;

/// <summary>Back-office endpoints. The policy on the class applies to every action: Admin role only (403 otherwise).</summary>
[Route("api/admin")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class AdminController(IAdminService admin) : ApiControllerBase
{
    [HttpGet("users")]
    [ProducesResponseType<PagedResult<AdminUserDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> GetUsers([FromQuery] PagingQuery query, CancellationToken ct)
        => Ok(await admin.GetUsersAsync(query, ct));

    [HttpGet("accounts")]
    [ProducesResponseType<PagedResult<AdminAccountDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AdminAccountDto>>> GetAccounts([FromQuery] AdminAccountQuery query, CancellationToken ct)
        => Ok(await admin.GetAccountsAsync(query, ct));

    /// <summary>Freeze or unfreeze an account. A reason is required and is written to the audit log.</summary>
    [HttpPatch("accounts/{id:guid}/status")]
    [ProducesResponseType<AdminAccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AdminAccountDto>> UpdateStatus(Guid id, UpdateAccountStatusRequest request, CancellationToken ct)
        => Ok(await admin.UpdateAccountStatusAsync(Caller, id, request, ct));

    [HttpGet("transactions/flagged")]
    [ProducesResponseType<PagedResult<TransactionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TransactionDto>>> GetFlagged([FromQuery] PagingQuery query, CancellationToken ct)
        => Ok(await admin.GetFlaggedTransactionsAsync(query, ct));

    [HttpGet("audit-logs")]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs([FromQuery] AuditLogQuery query, CancellationToken ct)
        => Ok(await admin.GetAuditLogsAsync(query, ct));
}
