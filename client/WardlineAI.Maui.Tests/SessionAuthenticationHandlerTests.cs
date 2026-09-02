using System.Net;
using System.Net.Http.Json;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

public class SessionAuthenticationHandlerTests
{
    [Fact]
    public async Task Every_request_carries_the_session_token()
    {
        var api = new FakeSessionApi();
        var (client, _) = CreateClient(api);

        var response = await client.GetAsync("/journal");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(
            api.ObservedAuthorizationHeaders.Skip(1),
            header => Assert.False(string.IsNullOrEmpty(header)));
    }

    [Fact]
    public async Task A_request_made_before_any_session_exists_creates_one()
    {
        var api = new FakeSessionApi();
        var (client, _) = CreateClient(api);

        await client.GetAsync("/journal");

        Assert.Equal(1, api.SessionsCreated);
    }

    [Fact]
    public async Task A_401_is_retried_once_with_a_replacement_session()
    {
        var api = new FakeSessionApi();
        var (client, store) = CreateClient(api);

        await client.GetAsync("/journal");
        api.RevokeAll();

        var response = await client.GetAsync("/journal");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, api.SessionsCreated);
        Assert.Equal(1, store.Clears);
    }

    [Fact]
    public async Task Request_content_survives_the_retry()
    {
        var api = new FakeSessionApi();
        var (client, _) = CreateClient(api);

        await client.GetAsync("/journal");
        api.RevokeAll();

        var response = await client.PostAsync("/journal", JsonContent.Create(new { note = "hello" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static (HttpClient Client, FakeSessionStore Store) CreateClient(FakeSessionApi api)
    {
        var store = new FakeSessionStore();

        // The session client talks to the API directly, exactly as it does in
        // MauiProgram: putting the auth handler in front of it would be a cycle.
        var sessionClient = new SessionClient(new HttpClient(api, disposeHandler: false)
        {
            BaseAddress = new Uri("http://api.test"),
        });

        var handler = new SessionAuthenticationHandler(new SessionService(sessionClient, store))
        {
            InnerHandler = api,
        };

        return (new HttpClient(handler) { BaseAddress = new Uri("http://api.test") }, store);
    }
}
