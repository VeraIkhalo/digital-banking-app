namespace DigitalBanking.Api.Common.Exceptions;

/// <summary>
/// Base type for expected, business-level failures. The global exception handler turns
/// these into ProblemDetails responses with the given status code. Anything that is NOT an
/// AppException is treated as an unexpected bug and returned as a generic 500.
/// </summary>
public abstract class AppException(string message, int statusCode, string title) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public class BadRequestException(string message)
    : AppException(message, StatusCodes.Status400BadRequest, "Bad request");

public class UnauthorizedException(string message)
    : AppException(message, StatusCodes.Status401Unauthorized, "Unauthorized");

public class ForbiddenException(string message)
    : AppException(message, StatusCodes.Status403Forbidden, "Forbidden");

public class NotFoundException(string message)
    : AppException(message, StatusCodes.Status404NotFound, "Not found");

public class ConflictException(string message)
    : AppException(message, StatusCodes.Status409Conflict, "Conflict");

/// <summary>A valid request that breaks a business rule (e.g. insufficient funds).</summary>
public class BusinessRuleException(string message)
    : AppException(message, StatusCodes.Status422UnprocessableEntity, "Business rule violation");
