using WardlineAI.Api.Configuration;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Middleware;

// Refuses an oversized request before any model binding reads it — TASK-032.
//
// Checked against Content-Length rather than by counting bytes as the body
// streams in: every real client here sends a normal, non-chunked JSON POST,
// which always carries one, so this catches the honest case cheaply,
// upfront, and with the calm, standard {"error":{...}} 413 body every other
// rejection in this API uses.
//
// It is not the only layer. A chunked request declares no Content-Length at
// all, so it passes this check unmeasured — Kestrel's own MaxRequestBodySize
// (configured once in Program.cs, to the same RequestLimits.MaxBodyBytes) is
// what actually bounds that path, enforced against the byte count as the
// body streams in rather than upfront. The two paths do not fail the same
// way: this middleware throws PayloadTooLargeException itself (413, the
// shaped body above); Kestrel's own limit surfaces as a BadHttpRequestException
// once something tries to read past it — model binding, ordinarily — which
// GlobalExceptionHandler already turns into a 400 through its existing
// BadHttpRequestException case, not a 413. Both refuse the oversized body
// before it is accepted in full; only the status code differs.
//
// Kestrel's limit cannot be exercised through WebApplicationFactory's
// in-memory TestServer — it never runs real Kestrel, so nothing in this
// codebase's test suite proves the chunked path actually rejects. That gap
// is deliberate rather than hidden: this middleware is what the test suite
// verifies directly, and the Kestrel line in Program.cs is depended on,
// unverified, for the one path this middleware structurally cannot see.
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
