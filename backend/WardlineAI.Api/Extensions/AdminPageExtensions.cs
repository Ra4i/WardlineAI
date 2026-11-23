using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace WardlineAI.Api.Extensions;

// The admin page: three static files under wwwroot/admin, served only under
// /admin and with their own headers. Nothing else in wwwroot is exposed,
// because this is the only place UseStaticFiles is called and it is scoped to
// that request path.
public static class AdminPageExtensions
{
    public const string Path = "/admin";

    // No framework, no CDN, no inline script or style -- which is what lets
    // this be as narrow as it is. 'self' covers admin.js, admin.css and the
    // fetch calls to this same origin; everything else is denied outright, so
    // an injected <img> or <iframe> has nowhere to phone home to.
    public const string ContentSecurityPolicy =
        "default-src 'none'; "
        + "script-src 'self'; "
        + "style-src 'self'; "
        + "connect-src 'self'; "
        + "img-src 'self'; "
        + "font-src 'self'; "
        + "form-action 'none'; "
        + "frame-ancestors 'none'; "
        + "base-uri 'none'";

    public static WebApplication UseWardlineAdminPage(this WebApplication app)
    {
        var root = System.IO.Path.Combine(app.Environment.ContentRootPath, "wwwroot", "admin");

        if (!Directory.Exists(root))
        {
            // Nothing to serve rather than a startup failure: the API is useful
            // without the page, and a publish that missed wwwroot should not
            // take the whole service down.
            app.Logger.LogWarning(
                "The admin page was not found at {Root}; {Path} will return 404.", root, Path);

            return app;
        }

        var provider = new PhysicalFileProvider(root);

        // An explicit, closed list: a file whose extension is not here is not
        // served at all, so dropping something unexpected into the folder
        // cannot publish it.
        var contentTypes = new FileExtensionContentTypeProvider(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".html"] = "text/html; charset=utf-8",
                [".css"] = "text/css; charset=utf-8",
                [".js"] = "text/javascript; charset=utf-8",
            });

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(Path),
            branch =>
            {
                branch.Use(async (context, next) =>
                {
                    var headers = context.Response.Headers;

                    headers["Content-Security-Policy"] = ContentSecurityPolicy;

                    // The page is served with explicit content types above; this
                    // stops a browser from second-guessing one of them.
                    headers["X-Content-Type-Options"] = "nosniff";

                    headers["Referrer-Policy"] = "no-referrer";
                    headers["X-Frame-Options"] = "DENY";

                    // An admin page has nothing to cache, and the token is in
                    // memory only -- but the markup names the endpoints, so it
                    // is kept out of shared caches.
                    headers["Cache-Control"] = "no-store";

                    await next();
                });

                branch.UseDefaultFiles(new DefaultFilesOptions
                {
                    RequestPath = Path,
                    FileProvider = provider,
                    DefaultFileNames = ["index.html"],
                });

                branch.UseStaticFiles(new StaticFileOptions
                {
                    RequestPath = Path,
                    FileProvider = provider,
                    ContentTypeProvider = contentTypes,

                    // Without this an unknown extension would be served as
                    // application/octet-stream; with it, it is not served.
                    ServeUnknownFileTypes = false,
                });
            });

        return app;
    }
}
