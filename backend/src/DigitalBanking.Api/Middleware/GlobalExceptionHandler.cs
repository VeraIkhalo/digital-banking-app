using DigitalBanking.Api.Common.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalBanking.Api.Middleware;

/// <summary>
/// Plugged into ASP.NET Core's exception-handling middleware (app.UseExceptionHandler()).
/// Any exception thrown anywhere in the pipeline ends up here and is converted into an
/// RFC 7807 ProblemDetails JSON response.
///  - AppException (expected business failure) -> its own status code and message.
///  - Anything else (a bug) -> 500 with a generic message. Internal details are logged, never returned.
/// </summary>
public class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem;

        if (exception is AppException appEx)
        {
            logger.LogInformation("Handled {ExceptionType}: {Message}", appEx.GetType().Name, appEx.Message);
            problem = new ProblemDetails
            {
                Status = appEx.StatusCode,
                Title = appEx.Title,
                Detail = appEx.Message
            };
        }
        else if (exception is DbUpdateConcurrencyException)
        {
            // Someone else changed the same row between our read and our write (RowVersion mismatch).
            logger.LogInformation("Concurrency conflict: {Message}", exception.Message);
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "The resource was modified by another request. Reload and try again."
            };
        }
        else if (exception is BadHttpRequestException badRequest)
        {
            problem = new ProblemDetails
            {
                Status = badRequest.StatusCode,
                Title = "Bad request",
                Detail = badRequest.Message
            };
        }
        else
        {
            logger.LogError(exception, "Unhandled exception");
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = "Please try again later. If the problem persists, contact support with the traceId."
            };
        }

        httpContext.Response.StatusCode = problem.Status.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
