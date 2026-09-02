using System.Net;
using System.Net.Http.Headers;

namespace WardlineAI.Maui.Services;

// Puts the anonymous session token on every request made through the API
// client, and recovers once from a token the API no longer accepts.
public sealed class SessionAuthenticationHandler(SessionService session) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await session.GetTokenAsync(cancellationToken);

        // Cloned up front: a retry needs an unsent message, and any request
        // content has to be buffered before the first send consumes it.
        var retry = await CloneAsync(request, cancellationToken);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode is not HttpStatusCode.Unauthorized)
        {
            retry.Dispose();
            return response;
        }

        // Exactly one retry, with a session created from scratch. A second 401
        // means the request is unauthorized for a reason a new token will not
        // fix, and retrying again would loop.
        response.Dispose();

        using (retry)
        {
            var replacement = await session.ReplaceAsync(token, cancellationToken);
            retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", replacement);

            return await base.SendAsync(retry, cancellationToken);
        }
    }

    private static async Task<HttpRequestMessage> CloneAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var option in (IDictionary<string, object?>)request.Options)
        {
            clone.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        }

        if (request.Content is not null)
        {
            await request.Content.LoadIntoBufferAsync(cancellationToken);

            var buffer = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            clone.Content = new ByteArrayContent(buffer);

            foreach (var header in request.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return clone;
    }
}
