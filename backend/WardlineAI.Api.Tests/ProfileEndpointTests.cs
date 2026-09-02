using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class ProfileEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task Mode_starts_null_for_a_new_session()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        Assert.NotNull(profile);
        Assert.Null(profile.Mode);
    }

    [Theory]
    [InlineData("problem")]
    [InlineData("parent")]
    [InlineData("friend")]
    public async Task Mode_can_be_set_and_is_reflected_by_get_profile(string mode)
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.Equal(mode, updated?.Mode);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");
        Assert.Equal(mode, profile?.Mode);
    }

    [Fact]
    public async Task Mode_is_persisted_on_the_user_row()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");
        await client.PatchAsJsonAsync("/profile/mode", new { mode = "parent" });

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(profile!.UserId));

        Assert.Equal(UserMode.Parent, user.Mode);
    }

    [Fact]
    public async Task Mode_can_be_changed_after_it_is_set()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.PatchAsJsonAsync("/profile/mode", new { mode = "problem" });
        await client.PatchAsJsonAsync("/profile/mode", new { mode = "friend" });

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");
        Assert.Equal("friend", profile?.Mode);
    }

    [Theory]
    [InlineData("sibling")]
    [InlineData("Problem")]
    [InlineData("PROBLEM")]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Invalid_mode_returns_400_in_the_standard_shape(string mode)
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task Missing_mode_returns_400_in_the_standard_shape()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { });

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task Malformed_body_returns_400_rather_than_500()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsync(
            "/profile/mode", new StringContent("{not json", Encoding.UTF8, "application/json"));

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task A_rejected_mode_leaves_the_stored_mode_untouched()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.PatchAsJsonAsync("/profile/mode", new { mode = "parent" });
        await client.PatchAsJsonAsync("/profile/mode", new { mode = "sibling" });

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");
        Assert.Equal("parent", profile?.Mode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PATCH")]
    public async Task Profile_requires_a_session(string method)
    {
        using var factory = CreateFactory();
        var path = method == "GET" ? "/profile" : "/profile/mode";

        var response = await factory.CreateClient().SendAsync(
            new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_session_whose_user_row_is_gone_is_unauthorized_not_a_500()
    {
        using var factory = CreateFactory();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestTokens.Issue(factory, Guid.NewGuid()));

        var response = await client.GetAsync("/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Two users must not see each other's mode: the id comes from the token,
    // never from the request.
    [Fact]
    public async Task Mode_is_scoped_to_the_session_that_set_it()
    {
        using var factory = CreateFactory();

        var first = await CreateSignedInClientAsync(factory);
        var second = await CreateSignedInClientAsync(factory);

        await first.PatchAsJsonAsync("/profile/mode", new { mode = "friend" });

        var profile = await second.GetFromJsonAsync<ProfileResponse>("/profile");
        Assert.Null(profile?.Mode);
    }

    private static async Task<HttpClient> CreateSignedInClientAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }

    private static async Task AssertBadRequestShapeAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");

        Assert.Contains(error.GetProperty("code").GetString(), new[] { "validation_error", "bad_request" });
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
    }
}
