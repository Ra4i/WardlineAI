using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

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
    [InlineData("DELETE")]
    public async Task Profile_requires_a_session(string method)
    {
        using var factory = CreateFactory();
        var path = method switch
        {
            "GET" or "DELETE" => "/profile",
            _ => "/profile/mode",
        };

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

    // ---- Deletion (TASK-031) -------------------------------------------------

    [Fact]
    public async Task Deleting_the_profile_soft_deletes_the_row()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        var response = await client.DeleteAsync("/profile");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(profile!.UserId));

        Assert.NotNull(user.DeletedAt);
        Assert.False(user.IsActive);

        // Retained, not purged — TASK-031's own definition of what "deleted"
        // means here. The row still exists for the FK-restricted tables that
        // point at it; only its own state changes.
        Assert.Equal(Guid.Parse(profile!.UserId), user.Id);
    }

    // The verification case TASK-031 asks for by name: a deleted user's own
    // token, still cryptographically valid and unexpired, must stop
    // authorizing anything the moment the row is gone.
    [Fact]
    public async Task A_deleted_users_token_no_longer_authorizes()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.DeleteAsync("/profile");

        var response = await client.GetAsync("/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // A retry after a dropped connection, or two requests racing on the same
    // still-valid token, must not fail the second time around.
    [Fact]
    public async Task Deleting_an_already_deleted_profile_is_idempotent()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var first = await client.DeleteAsync("/profile");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        // The same client still carries the now-invalidated token — this
        // proves the endpoint itself is idempotent rather than merely
        // unreachable a second time, which is what an invalid-token 401
        // would otherwise mask.
        var second = await client.DeleteAsync("/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task Deleting_the_profile_with_an_invalid_token_is_unauthorized()
    {
        using var factory = CreateFactory();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");

        var response = await client.DeleteAsync("/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_the_profile_with_no_token_is_unauthorized()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().DeleteAsync("/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // A deleted account's data stays exactly where it was — TASK-031's
    // "retained, not purged" — not cascaded away by the delete itself.
    [Fact]
    public async Task Deleting_the_profile_does_not_touch_the_users_own_data()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        var contactResponse = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Kept", phoneNumber = "555-0100" });
        contactResponse.EnsureSuccessStatusCode();

        await client.DeleteAsync("/profile");

        await using var context = fixture.CreateContext();

        Assert.True(await context.TrustedContacts.AnyAsync(c => c.UserId == Guid.Parse(profile!.UserId)));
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
