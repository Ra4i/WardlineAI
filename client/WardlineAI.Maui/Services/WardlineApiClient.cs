namespace WardlineAI.Maui.Services;

// The typed client every feature service uses. Its pipeline includes
// SessionAuthenticationHandler, so callers never touch the token themselves.
public sealed class WardlineApiClient(HttpClient httpClient)
{
    // Exposed so feature services can issue their own requests through the
    // authenticated pipeline without each needing a typed client of its own.
    public HttpClient Http => httpClient;
}
