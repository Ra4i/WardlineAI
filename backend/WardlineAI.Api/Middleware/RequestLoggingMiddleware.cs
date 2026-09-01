using System.Diagnostics;

namespace WardlineAI.Api.Middleware;

// Logs method, path, status and duration.
// Request and response bodies are deliberately never logged: they carry chat
// messages and journal entries. Query strings are omitted for the same reason.
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            await next(context);
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(startedAt);

            logger.LogInformation(
                "{Method} {Path} responded {StatusCode} in {ElapsedMilliseconds:F1} ms",
                context.Request.Method,
                context.Request.Path,
                context.Response.StatusCode,
                elapsed.TotalMilliseconds);
        }
    }
}
