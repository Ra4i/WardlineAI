using Microsoft.AspNetCore.Diagnostics;

namespace WardlineAI.Api.Errors;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Unknown exceptions get a generic message: internals must not leak to clients.
        var (statusCode, code, message) = exception switch
        {
            ApiException apiException => (apiException.StatusCode, apiException.Code, apiException.Message),

            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.BadRequest,
                "The request could not be parsed."),

            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Internal,
                "An unexpected error occurred."),
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning(
                "Request to {Method} {Path} failed with {StatusCode} ({Code})",
                httpContext.Request.Method,
                httpContext.Request.Path,
                statusCode,
                code);
        }

        // Too late to change the status once the body is streaming.
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(ApiError.Create(code, message), cancellationToken);
        return true;
    }
}
