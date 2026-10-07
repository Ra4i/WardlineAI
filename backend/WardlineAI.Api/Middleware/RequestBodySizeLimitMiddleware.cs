using WardlineAI.Api.Configuration;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Middleware;

public sealed class RequestBodySizeLimitMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength is { } length && length > RequestLimits.MaxBodyBytes)
        {
            throw new PayloadTooLargeException();
        }

        return next(context);
    }
}
