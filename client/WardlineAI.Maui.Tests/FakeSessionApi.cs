using System.Net;
using System.Net.Http.Json;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// A stand-in for the API's /session endpoints, plus one protected route, so the
// client's session handling can be exercised end to end without a server.
public sealed class FakeSessionApi : HttpMessageHandler
{
    private readonly HashSet<string> _validTokens = [];
    private int _issued;

    public int SessionsCreated { get; private set; }

    public int Refreshes { get; private set; }

    public List<string?> ObservedAuthorizationHeaders { get; } = [];

    // Simulates the token being rejected — expired, or the API's signing key
    // rotated. The client cannot tell the difference and should not care.
    public void RevokeAll() => _validTokens.Clear();

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = request.Headers.Authorization?.Parameter;
        ObservedAuthorizationHeaders.Add(token);

        var path = request.RequestUri!.AbsolutePath;

        if (path == "/session" && request.Method == HttpMethod.Post)
        {
            SessionsCreated++;
            return Json(HttpStatusCode.Created, Issue(Guid.NewGuid().ToString()));
        }

        if (path == "/session" && request.Method == HttpMethod.Get)
        {
            Refreshes++;

            return token is not null && _validTokens.Contains(token)
                ? Json(HttpStatusCode.OK, Issue(UserIdOf(token)))
                : new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        // Any other route stands in for a protected feature endpoint.
        await Task.Yield();

        return token is not null && _validTokens.Contains(token)
            ? new HttpResponseMessage(HttpStatusCode.OK)
            : new HttpResponseMessage(HttpStatusCode.Unauthorized);
    }

    // Tokens are "userId#sequence" so a test can tell a reissued token from the
    // one it replaced while still recovering the user behind it.
    private SessionResponse Issue(string userId)
    {
        var token = $"{userId}#{++_issued}";
        _validTokens.Add(token);

        return new SessionResponse(token, userId, DateTimeOffset.UtcNow.AddDays(90));
    }

    private static string UserIdOf(string token) => token.Split('#')[0];

    private static HttpResponseMessage Json(HttpStatusCode status, SessionResponse body) =>
        new(status) { Content = JsonContent.Create(body) };
}
