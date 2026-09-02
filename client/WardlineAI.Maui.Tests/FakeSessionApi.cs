using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// A stand-in for the API's /session and /profile endpoints, plus one protected
// route, so the client can be exercised end to end without a server. Mode is
// held per user, which is what makes a simulated restart meaningful.
public sealed class FakeSessionApi : HttpMessageHandler
{
    private readonly HashSet<string> _validTokens = [];
    private readonly Dictionary<string, string?> _modes = [];
    private int _issued;

    public int SessionsCreated { get; private set; }

    public int Refreshes { get; private set; }

    public int ModeUpdates { get; private set; }

    public List<string?> ObservedAuthorizationHeaders { get; } = [];

    // Simulates the API refusing the next mode update — a 500, a rejected
    // value, a proxy in the way. The client must not navigate on a failure.
    public bool FailNextModeUpdate { get; set; }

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
            return Json(HttpStatusCode.Created, Issue(NewUser()));
        }

        var authenticated = token is not null && _validTokens.Contains(token);

        if (!authenticated)
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        var userId = UserIdOf(token!);

        switch (path)
        {
            case "/session" when request.Method == HttpMethod.Get:
                Refreshes++;
                return Json(HttpStatusCode.OK, Issue(userId));

            case "/profile" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, new ProfileResponse(userId, _modes[userId]));

            case "/profile/mode" when request.Method == HttpMethod.Patch:
                return await UpdateModeAsync(userId, request, cancellationToken);
        }

        // Any other route stands in for a protected feature endpoint.
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> UpdateModeAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ModeUpdates++;

        if (FailNextModeUpdate)
        {
            FailNextModeUpdate = false;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }

        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var mode = body.TryGetProperty("mode", out var value) ? value.GetString() : null;

        // Mirrors the API: an unrecognised value is a 400 and changes nothing.
        if (!AppModes.TryParse(mode, out var parsed))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        _modes[userId] = AppModes.ToWire(parsed);

        return Json(HttpStatusCode.OK, new ProfileResponse(userId, _modes[userId]));
    }

    private string NewUser()
    {
        var userId = Guid.NewGuid().ToString();
        _modes[userId] = null;

        return userId;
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

    private static HttpResponseMessage Json<T>(HttpStatusCode status, T body) =>
        new(status) { Content = JsonContent.Create(body) };
}
