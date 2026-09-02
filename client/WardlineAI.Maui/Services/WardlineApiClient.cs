using System.Net.Http.Json;

namespace WardlineAI.Maui.Services;

// The typed client every feature service will use. Its pipeline includes
// SessionAuthenticationHandler, so callers never touch the token themselves.
public sealed class WardlineApiClient(HttpClient httpClient)
{
    // Exposed so feature services added later can issue their own requests
    // through the authenticated pipeline without each needing a typed client.
    public HttpClient Http => httpClient;

    // Round-trips the stored token through the authenticated pipeline and
    // returns the anonymous id the API sees. Used by the launch screen to show
    // that a relaunch reuses the same session.
    public async Task<string> GetUserIdAsync(CancellationToken cancellationToken = default)
    {
        var session = await httpClient.GetFromJsonAsync<SessionResponse>("/session", cancellationToken);

        return session?.UserId ?? throw new InvalidOperationException("The API returned an empty session response.");
    }
}
