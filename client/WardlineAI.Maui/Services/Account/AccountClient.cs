using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Account;

// POST /auth/login, on a plain HttpClient with no session handler attached.
// Deliberate: SessionAuthenticationHandler asks SessionService for a token
// before every request and would create an anonymous session if there were
// none, and logging in is the one request that must not depend on holding one.
public sealed class AccountClient(HttpClient httpClient)
{
    public async Task<HttpResponseMessage> LoginAsync(
        string username, string password, CancellationToken cancellationToken = default) =>
        await httpClient.PostAsJsonAsync(
            "/auth/login", new { username, password }, cancellationToken);
}
