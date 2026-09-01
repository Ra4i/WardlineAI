using WardlineAI.Api.Errors;
using WardlineAI.Api.Middleware;

namespace WardlineAI.Api.Extensions;

public static class ApplicationBuilderExtensions
{
    public static IApplicationBuilder UseWardlineRequestLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestLoggingMiddleware>();

    // Gives status codes produced without an exception (an unmatched route,
    // say) the same body shape as handled exceptions.
    public static IApplicationBuilder UseWardlineStatusCodeResponses(this IApplicationBuilder app) =>
        app.UseStatusCodePages(async context =>
        {
            var response = context.HttpContext.Response;

            if (response.HasStarted)
            {
                return;
            }

            var code = ErrorCodes.ForStatusCode(response.StatusCode);
            var message = response.StatusCode switch
            {
                StatusCodes.Status400BadRequest => "The request was invalid.",
                StatusCodes.Status401Unauthorized => "Authentication is required.",
                StatusCodes.Status403Forbidden => "You do not have access to this resource.",
                StatusCodes.Status404NotFound => "The requested resource was not found.",
                _ => "The request could not be completed.",
            };

            await response.WriteAsJsonAsync(ApiError.Create(code, message));
        });
}
