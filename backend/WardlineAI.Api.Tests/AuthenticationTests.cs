using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class AuthenticationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Protected_route_returns_the_users_guid_for_a_valid_token()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);

        var response = await Request(factory, "/test-protected/whoami", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal(userId.ToString(), body?["userId"]);
    }

    [Fact]
    public async Task Named_session_policy_accepts_the_same_token()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);

        var response = await Request(factory, "/test-protected/whoami-by-policy", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal(userId.ToString(), body?["userId"]);
    }

    [Fact]
    public async Task Missing_token_returns_401_in_the_standard_shape()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().GetAsync("/test-protected/whoami");

        await AssertUnauthorizedShapeAsync(response);
    }

    [Fact]
    public async Task Expired_token_returns_401_in_the_standard_shape()
    {
        using var factory = new WardlineApiFactory();

        var response = await Request(
            factory, "/test-protected/whoami", TestTokens.IssueExpired(factory, Guid.NewGuid()));

        await AssertUnauthorizedShapeAsync(response);
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.this-is-not-base64-json.signature")]
    [InlineData("")]
    public async Task Malformed_token_returns_401_in_the_standard_shape(string token)
    {
        using var factory = new WardlineApiFactory();

        var response = await Request(factory, "/test-protected/whoami", token);

        await AssertUnauthorizedShapeAsync(response);
    }

    [Fact]
    public async Task Token_signed_with_another_key_returns_401()
    {
        using var factory = new WardlineApiFactory();

        var forged = TestTokens.Issue(
            factory, Guid.NewGuid(), signingKey: "a-completely-different-signing-key-32");

        var response = await Request(factory, "/test-protected/whoami", forged);

        await AssertUnauthorizedShapeAsync(response);
    }

    [Fact]
    public async Task Anonymous_routes_stay_open_and_report_no_user()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/test-protected/open");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, bool>>();
        Assert.False(body?["authenticated"]);
    }

    [Fact]
    public async Task Health_stays_open_with_authentication_enabled()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    private static async Task<(string Token, Guid UserId)> SignedInAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        return (session!.SessionToken, Guid.Parse(session.UserId));
    }

    private static async Task<HttpResponseMessage> Request(
        WardlineApiFactory factory, string path, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.GetAsync(path);
    }

    private static async Task AssertUnauthorizedShapeAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");

        Assert.Equal("unauthorized", error.GetProperty("code").GetString());
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
    }
}
