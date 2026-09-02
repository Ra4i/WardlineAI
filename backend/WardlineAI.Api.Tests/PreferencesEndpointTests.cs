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
public class PreferencesEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task A_new_user_starts_on_the_documented_defaults()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var preferences = await client.GetFromJsonAsync<UserPreferences>("/preferences");

        Assert.Equal(UserPreferences.Default, preferences);
        Assert.True(preferences!.NotificationsEnabled);
        Assert.False(preferences.SafeModeDefault);
        Assert.False(preferences.AppLockEnabled);
        Assert.Equal("bg", preferences.Language);
    }

    [Fact]
    public async Task Defaults_are_serialised_with_the_documented_key_names()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var body = await client.GetFromJsonAsync<JsonElement>("/preferences");

        Assert.Equal(
            ["appLockEnabled", "language", "notificationsEnabled", "safeModeDefault"],
            body.EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task A_partial_update_leaves_the_other_preferences_alone()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/preferences", new { appLockEnabled = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<UserPreferences>();

        Assert.True(updated!.AppLockEnabled);
        Assert.True(updated.NotificationsEnabled);
        Assert.False(updated.SafeModeDefault);
        Assert.Equal("bg", updated.Language);
    }

    [Fact]
    public async Task An_update_is_readable_afterwards_and_stored_on_the_row()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var userId = await UserIdOfAsync(client);

        await client.PatchAsJsonAsync(
            "/preferences", new { notificationsEnabled = false, language = "en" });

        var reread = await client.GetFromJsonAsync<UserPreferences>("/preferences");
        Assert.False(reread!.NotificationsEnabled);
        Assert.Equal("en", reread.Language);

        // And the row itself, not just the response.
        await using var context = fixture.CreateContext();
        var stored = await context.Users.SingleAsync(user => user.Id == userId);
        Assert.Equal(reread, stored.Preferences);
    }

    [Fact]
    public async Task Every_preference_can_be_set_at_once()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/preferences", new
        {
            notificationsEnabled = false,
            safeModeDefault = true,
            appLockEnabled = true,
            language = "en",
        });

        var updated = await response.Content.ReadFromJsonAsync<UserPreferences>();

        Assert.Equal(
            new UserPreferences
            {
                NotificationsEnabled = false,
                SafeModeDefault = true,
                AppLockEnabled = true,
                Language = "en",
            },
            updated);
    }

    [Fact]
    public async Task An_empty_update_changes_nothing()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.PatchAsJsonAsync("/preferences", new { safeModeDefault = true });
        var response = await client.PatchAsJsonAsync("/preferences", new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<UserPreferences>();
        Assert.True(updated!.SafeModeDefault);
    }

    [Fact]
    public async Task An_unknown_key_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync(
            "/preferences", new { notificationsEnabled = false, colourScheme = "dark" });

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task A_misspelled_key_is_rejected_rather_than_silently_dropped()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/preferences", new { notificationsEnable = false });

        await AssertBadRequestShapeAsync(response);
    }

    [Theory]
    [InlineData(@"{""notificationsEnabled"": ""yes""}")]
    [InlineData(@"{""appLockEnabled"": 1}")]
    [InlineData(@"{""language"": 42}")]
    [InlineData(@"{""safeModeDefault"": false, ""extra"": true}")]
    [InlineData("{not json")]
    public async Task A_wrong_value_type_is_rejected(string body)
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsync(
            "/preferences", new StringContent(body, Encoding.UTF8, "application/json"));

        await AssertBadRequestShapeAsync(response);
    }

    [Theory]
    [InlineData("de")]
    [InlineData("BG")]
    [InlineData("")]
    [InlineData("bulgarian")]
    public async Task An_unsupported_language_is_rejected(string language)
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PatchAsJsonAsync("/preferences", new { language });

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task A_rejected_update_leaves_the_stored_preferences_untouched()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.PatchAsJsonAsync("/preferences", new { safeModeDefault = true });
        await client.PatchAsJsonAsync("/preferences", new { safeModeDefault = false, language = "de" });

        var preferences = await client.GetFromJsonAsync<UserPreferences>("/preferences");
        Assert.True(preferences!.SafeModeDefault);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PATCH")]
    public async Task Preferences_require_a_session(string method)
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().SendAsync(
            new HttpRequestMessage(new HttpMethod(method), "/preferences"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Preferences_are_scoped_to_the_session_that_set_them()
    {
        using var factory = CreateFactory();

        var first = await CreateSignedInClientAsync(factory);
        var second = await CreateSignedInClientAsync(factory);

        await first.PatchAsJsonAsync("/preferences", new { appLockEnabled = true });

        var preferences = await second.GetFromJsonAsync<UserPreferences>("/preferences");
        Assert.False(preferences!.AppLockEnabled);
    }

    // Preferences and mode live on the same row; updating one must not disturb
    // the other.
    [Fact]
    public async Task Updating_preferences_leaves_the_chosen_mode_alone()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        await client.PatchAsJsonAsync("/profile/mode", new { mode = "parent" });
        await client.PatchAsJsonAsync("/preferences", new { language = "en" });

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");
        Assert.Equal("parent", profile?.Mode);
    }

    private static async Task<Guid> UserIdOfAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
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
