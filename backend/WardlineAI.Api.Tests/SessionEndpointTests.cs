using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Tests;

// Session issuance writes a users row, so these run against the shared
// throwaway PostgreSQL container rather than the unreachable test connection
// string.
[Collection(nameof(PostgresCollection))]
public class SessionEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task Post_session_creates_a_user_and_returns_a_token()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);
        Assert.NotEmpty(session.SessionToken);
        Assert.True(Guid.TryParse(session.UserId, out var userId));
        Assert.True(session.ExpiresAt > DateTimeOffset.UtcNow.AddDays(30));

        await using var context = fixture.CreateContext();
        Assert.NotNull(await context.Users.SingleOrDefaultAsync(user => user.Id == userId));
    }

    [Fact]
    public async Task Post_session_stores_no_personal_information()
    {
        using var factory = CreateFactory();

        var session = await CreateSessionAsync(factory);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(session.UserId));

        // There is no Email, PasswordHash, DisplayName, PhoneNumber or
        // DateOfBirth to assert is null — the entity has no such properties and
        // the table has no such columns. SchemaTests holds that line; what is
        // left to check here is that the row the endpoint writes carries
        // nothing beyond an opaque id and the documented defaults.
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Null(user.Mode);
        Assert.Equal(UserPreferences.Default, user.Preferences);
    }

    [Fact]
    public async Task Issued_token_carries_nothing_but_the_users_guid_and_its_timing_claims()
    {
        using var factory = CreateFactory();

        var session = await CreateSessionAsync(factory);
        var token = new JsonWebToken(session.SessionToken);

        Assert.Equal(
            [
                JwtRegisteredClaimNames.Aud,
                JwtRegisteredClaimNames.Exp,
                JwtRegisteredClaimNames.Iat,
                JwtRegisteredClaimNames.Iss,
                JwtRegisteredClaimNames.Jti,
                JwtRegisteredClaimNames.Nbf,
                JwtRegisteredClaimNames.Sub,
            ],
            token.Claims.Select(claim => claim.Type).Distinct().Order());

        Assert.Equal(session.UserId, token.Subject);
    }

    [Fact]
    public async Task Two_sessions_are_two_separate_anonymous_users()
    {
        using var factory = CreateFactory();

        var first = await CreateSessionAsync(factory);
        var second = await CreateSessionAsync(factory);

        Assert.NotEqual(first.UserId, second.UserId);
    }

    [Fact]
    public async Task Get_session_reissues_a_token_for_the_same_user()
    {
        using var factory = CreateFactory();

        var created = await CreateSessionAsync(factory);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", created.SessionToken);

        var response = await client.GetAsync("/session");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var reissued = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(reissued);
        Assert.Equal(created.UserId, reissued.UserId);
        Assert.NotEmpty(reissued.SessionToken);
        Assert.True(reissued.ExpiresAt >= created.ExpiresAt);
    }

    [Fact]
    public async Task Get_session_without_a_token_returns_401_and_creates_nothing()
    {
        using var factory = CreateFactory();

        await using var context = fixture.CreateContext();
        var before = await context.Users.CountAsync();

        var response = await factory.CreateClient().GetAsync("/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(before, await context.Users.CountAsync());
    }

    private static async Task<SessionResponse> CreateSessionAsync(WardlineApiFactory factory)
    {
        var response = await factory.CreateClient().PostAsync("/session", null);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }
}
