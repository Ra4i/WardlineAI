namespace WardlineAI.Api.Errors;

public abstract class ApiException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed class ValidationException(string message = "The request was invalid.")
    : ApiException(ErrorCodes.Validation, message, StatusCodes.Status400BadRequest);

// Safe Mode cannot be on with nobody to tell. A code of its own, so the app can
// answer in Bulgarian without reading the English message.
public sealed class SafeModeNeedsContactException(
    string message = "Choose at least one trusted contact to turn Safe Mode on.")
    : ApiException(ErrorCodes.SafeModeNeedsContact, message, StatusCodes.Status400BadRequest);

public sealed class NotFoundException(string message = "The requested resource was not found.")
    : ApiException(ErrorCodes.NotFound, message, StatusCodes.Status404NotFound);

public sealed class UnauthorizedException(string message = "Authentication is required.")
    : ApiException(ErrorCodes.Unauthorized, message, StatusCodes.Status401Unauthorized);

public sealed class ForbiddenException(string message = "You do not have access to this resource.")
    : ApiException(ErrorCodes.Forbidden, message, StatusCodes.Status403Forbidden);

public sealed class ConflictException(string message = "The request conflicts with the current state.")
    : ApiException(ErrorCodes.Conflict, message, StatusCodes.Status409Conflict);

public sealed class UsernameTakenException(string message)
    : ApiException(ErrorCodes.UsernameTaken, message, StatusCodes.Status409Conflict);

public sealed class CredentialsAlreadySetException(string message)
    : ApiException(ErrorCodes.CredentialsAlreadySet, message, StatusCodes.Status409Conflict);

// Thrown where a limit cannot be a rate-limiting policy because the key is in
// the request body (the username being logged into or claimed). Answers in the
// same shape, and with the same code, as the limiter's own rejections.
public sealed class TooManyRequestsException(string message = "Too many requests.")
    : ApiException(ErrorCodes.RateLimited, message, StatusCodes.Status429TooManyRequests);

public sealed class PayloadTooLargeException(string message = "The request body is too large.")
    : ApiException(ErrorCodes.PayloadTooLarge, message, StatusCodes.Status413PayloadTooLarge);
