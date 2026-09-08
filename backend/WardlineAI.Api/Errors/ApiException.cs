namespace WardlineAI.Api.Errors;

// Base for exceptions whose message is safe to return to the caller.
// Anything else surfaces as a generic 500.
public abstract class ApiException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed class ValidationException(string message = "The request was invalid.")
    : ApiException(ErrorCodes.Validation, message, StatusCodes.Status400BadRequest);

public sealed class NotFoundException(string message = "The requested resource was not found.")
    : ApiException(ErrorCodes.NotFound, message, StatusCodes.Status404NotFound);

public sealed class UnauthorizedException(string message = "Authentication is required.")
    : ApiException(ErrorCodes.Unauthorized, message, StatusCodes.Status401Unauthorized);

public sealed class ForbiddenException(string message = "You do not have access to this resource.")
    : ApiException(ErrorCodes.Forbidden, message, StatusCodes.Status403Forbidden);

public sealed class PayloadTooLargeException(string message = "The request body is too large.")
    : ApiException(ErrorCodes.PayloadTooLarge, message, StatusCodes.Status413PayloadTooLarge);
