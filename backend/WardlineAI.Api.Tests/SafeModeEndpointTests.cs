using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class SafeModeEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task A_new_user_has_safe_mode_off()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var status = await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode");

        Assert.False(status!.IsActive);
        Assert.Null(status.ActivatedAt);
        Assert.Empty(status.TrustedContactIds);
    }

    [Fact]
    public async Task Activating_requires_at_least_one_trusted_contact()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/safe-mode/activate", new { trustedContactIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // A code of its own, so the app can answer in Bulgarian, and a message
        // that says what to do rather than naming a JSON field.
        var body = await response.Content.ReadAsStringAsync();
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var error = json.RootElement.GetProperty("error");
        Assert.Equal("safe_mode_needs_contact", error.GetProperty("code").GetString());
        Assert.Equal("Choose at least one trusted contact to turn Safe Mode on.", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Activating_without_the_list_at_all_is_the_same_clear_refusal()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync("/safe-mode/activate", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("safe_mode_needs_contact", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Settings_cannot_empty_the_designated_contacts()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);
        await ActivateAsync(client, contact.Id);

        var response = await client.PatchAsJsonAsync(
            "/safe-mode/settings", new { trustedContactIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("safe_mode_needs_contact", await response.Content.ReadAsStringAsync());
        Assert.True((await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!.IsActive);
    }

    [Fact]
    public async Task Deleting_the_last_designated_contact_turns_safe_mode_off_and_deletes_the_location()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var only = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, only.Id);
        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 42.7, longitude = 23.3 });

        var deleted = await client.DeleteAsync($"/trusted-contacts/{only.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var status = (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!;
        Assert.False(status.IsActive);
        Assert.Null(status.ActivatedAt);
        Assert.Null(status.LastActivityAt);
        Assert.Empty(status.TrustedContactIds);
        Assert.Equal("contacts_removed", status.Notice);

        await using var context = fixture.CreateContext();
        Assert.False(await context.SafeModeLocations.AnyAsync(l => l.UserId == userId));

        // A location ping is refused now, as for any inactive Safe Mode.
        var ping = await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });
        Assert.Equal(HttpStatusCode.BadRequest, ping.StatusCode);
    }

    [Fact]
    public async Task The_notice_is_shown_on_every_load_until_dismissed_and_then_gone()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var only = await CreateContactAsync(client);
        await ActivateAsync(client, only.Id);
        await client.DeleteAsync($"/trusted-contacts/{only.Id}");

        // A status load that shows no screen (the launch sync) must not use it up.
        Assert.Equal("contacts_removed", (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!.Notice);
        Assert.Equal("contacts_removed", (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!.Notice);

        var dismissed = await client.PostAsync("/safe-mode/notice/dismiss", null);
        Assert.Equal(HttpStatusCode.NoContent, dismissed.StatusCode);

        Assert.Null((await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!.Notice);
    }

    [Fact]
    public async Task Turning_safe_mode_on_again_clears_a_pending_notice()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var first = await CreateContactAsync(client);
        await ActivateAsync(client, first.Id);
        await client.DeleteAsync($"/trusted-contacts/{first.Id}");

        var second = await CreateContactAsync(client);
        await ActivateAsync(client, second.Id);

        var status = (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!;
        Assert.True(status.IsActive);
        Assert.Null(status.Notice);
    }

    [Fact]
    public async Task Deleting_one_of_several_designated_contacts_leaves_safe_mode_on_with_no_notice()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var first = await CreateContactAsync(client);
        var second = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await client.PostAsJsonAsync(
            "/safe-mode/activate", new { trustedContactIds = new[] { first.Id, second.Id } });
        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });

        await client.DeleteAsync($"/trusted-contacts/{first.Id}");

        var status = (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!;
        Assert.True(status.IsActive);
        Assert.Equal([second.Id], status.TrustedContactIds);
        Assert.Null(status.Notice);

        await using var context = fixture.CreateContext();
        Assert.True(await context.SafeModeLocations.AnyAsync(l => l.UserId == userId));
    }

    [Fact]
    public async Task Deleting_a_contact_that_is_not_designated_leaves_safe_mode_alone()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var designated = await CreateContactAsync(client);
        var other = await CreateContactAsync(client);
        await ActivateAsync(client, designated.Id);

        await client.DeleteAsync($"/trusted-contacts/{other.Id}");

        var status = (await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!;
        Assert.True(status.IsActive);
        Assert.Null(status.Notice);
    }

    [Fact]
    public async Task Deleting_a_contact_while_safe_mode_is_off_leaves_no_notice()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);

        await client.DeleteAsync($"/trusted-contacts/{contact.Id}");

        Assert.Null((await client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode"))!.Notice);
    }

    [Fact]
    public async Task Activating_with_a_contact_that_does_not_belong_to_the_caller_is_rejected()
    {
        using var factory = CreateFactory();
        var owner = await CreateSignedInClientAsync(factory);
        var stranger = await CreateSignedInClientAsync(factory);

        var contact = await CreateContactAsync(owner);

        var response = await stranger.PostAsJsonAsync(
            "/safe-mode/activate", new { trustedContactIds = new[] { contact.Id } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Activating_turns_safe_mode_on_and_records_the_designated_contact()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);

        var response = await client.PostAsJsonAsync(
            "/safe-mode/activate",
            new { trustedContactIds = new[] { contact.Id }, inactivityThresholdMinutes = 30 });

        var status = await response.Content.ReadFromJsonAsync<SafeModeStatusResponse>();

        Assert.True(status!.IsActive);
        Assert.NotNull(status.ActivatedAt);
        Assert.Equal(30, status.InactivityThresholdMinutes);
        Assert.Equal([contact.Id], status.TrustedContactIds);
    }

    [Fact]
    public async Task A_location_update_is_refused_while_safe_mode_is_off()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var userId = await UserIdOfAsync(client);

        var response = await client.PostAsJsonAsync(
            "/safe-mode/location", new { latitude = 42.7, longitude = 23.3 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.False(await context.SafeModeLocations.AnyAsync(l => l.UserId == userId));
    }

    [Fact]
    public async Task A_location_update_is_accepted_while_safe_mode_is_on()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id);

        var response = await client.PostAsJsonAsync(
            "/safe-mode/location", new { latitude = 42.7, longitude = 23.3 });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var context = fixture.CreateContext();
        var location = await context.SafeModeLocations.SingleAsync(l => l.UserId == userId);
        Assert.Equal("42.7", TestEncryption.Service.Decrypt(location.EncryptedLatitude));
        Assert.Equal("23.3", TestEncryption.Service.Decrypt(location.EncryptedLongitude));
    }

    [Fact]
    public async Task A_second_location_update_overwrites_the_first_rather_than_accumulating()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id);

        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });
        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 2.0, longitude = 2.0 });

        await using var context = fixture.CreateContext();
        var rows = await context.SafeModeLocations.Where(l => l.UserId == userId).ToListAsync();

        var only = Assert.Single(rows);
        Assert.Equal("2", TestEncryption.Service.Decrypt(only.EncryptedLatitude));
        Assert.Equal("2", TestEncryption.Service.Decrypt(only.EncryptedLongitude));
    }

    [Fact]
    public async Task Deactivating_deletes_the_cached_location_rather_than_marking_it_stale()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id);
        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });

        var deactivateResponse = await client.PostAsync("/safe-mode/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        var status = await deactivateResponse.Content.ReadFromJsonAsync<SafeModeStatusResponse>();
        Assert.False(status!.IsActive);

        await using var context = fixture.CreateContext();
        Assert.False(await context.SafeModeLocations.AnyAsync(l => l.UserId == userId));
    }

    [Fact]
    public async Task A_location_update_is_refused_again_after_deactivating()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);

        await ActivateAsync(client, contact.Id);
        await client.PostAsync("/safe-mode/deactivate", null);

        var response = await client.PostAsJsonAsync(
            "/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Settings_can_change_the_threshold_without_deactivating()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var contact = await CreateContactAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 30);

        var response = await client.PatchAsJsonAsync(
            "/safe-mode/settings", new { inactivityThresholdMinutes = 90 });
        var status = await response.Content.ReadFromJsonAsync<SafeModeStatusResponse>();

        Assert.True(status!.IsActive);
        Assert.Equal(90, status.InactivityThresholdMinutes);
    }

    [Fact]
    public async Task Settings_can_replace_the_designated_contacts()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var first = await CreateContactAsync(client);
        var second = await CreateContactAsync(client);

        await ActivateAsync(client, first.Id);

        var response = await client.PatchAsJsonAsync(
            "/safe-mode/settings", new { trustedContactIds = new[] { second.Id } });
        var status = await response.Content.ReadFromJsonAsync<SafeModeStatusResponse>();

        Assert.Equal([second.Id], status!.TrustedContactIds);
    }

    [Fact]
    public async Task Safe_mode_requires_a_session()
    {
        using var factory = CreateFactory();
        var anonymous = factory.CreateClient();

        var getResponse = await anonymous.GetAsync("/safe-mode");
        Assert.Equal(HttpStatusCode.Unauthorized, getResponse.StatusCode);

        var activateResponse = await anonymous.PostAsJsonAsync(
            "/safe-mode/activate", new { trustedContactIds = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Unauthorized, activateResponse.StatusCode);

        var locationResponse = await anonymous.PostAsJsonAsync(
            "/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });
        Assert.Equal(HttpStatusCode.Unauthorized, locationResponse.StatusCode);
    }

    private static async Task<TrustedContactResponse> CreateContactAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Contact", phoneNumber = "555-0100" });

        return (await response.Content.ReadFromJsonAsync<TrustedContactResponse>())!;
    }

    private static async Task ActivateAsync(HttpClient client, string contactId, int? thresholdMinutes = null)
    {
        var response = await client.PostAsJsonAsync(
            "/safe-mode/activate",
            new { trustedContactIds = new[] { contactId }, inactivityThresholdMinutes = thresholdMinutes });

        response.EnsureSuccessStatusCode();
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
}
