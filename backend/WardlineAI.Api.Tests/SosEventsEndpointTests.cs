using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class SosEventsEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    // TASK-024's own verification line: triggering SOS on a zero-setup
    // account (no trusted contact) still logs the event.
    [Fact]
    public async Task An_sos_trigger_with_no_trusted_contact_still_logs_the_event()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var userId = await UserIdOfAsync(client);

        var response = await client.PostAsync("/sos-events", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<SosEventResponse>();
        Assert.False(body!.ContactNotified);
        Assert.Equal(SosNotificationStatuses.NotApplicable, body.NotificationStatus);

        await using var context = fixture.CreateContext();
        var stored = await context.SosEvents.SingleAsync(row => row.UserId == userId);
        Assert.Equal(SosEventStatuses.Triggered, stored.Status);
    }

    [Fact]
    public async Task An_sos_trigger_with_a_trusted_contact_starts_out_pending()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var contactResponse = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Contact", phoneNumber = "555-0100" });
        contactResponse.EnsureSuccessStatusCode();

        var response = await client.PostAsync("/sos-events", null);
        var body = await response.Content.ReadFromJsonAsync<SosEventResponse>();

        Assert.Equal(SosNotificationStatuses.Pending, body!.NotificationStatus);
    }

    // Every trigger is its own row — repeated SOS presses each get their own
    // audit entry, never deduplicated or merged.
    [Fact]
    public async Task Every_trigger_creates_its_own_row()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);
        var userId = await UserIdOfAsync(client);

        await client.PostAsync("/sos-events", null);
        await client.PostAsync("/sos-events", null);
        await client.PostAsync("/sos-events", null);

        await using var context = fixture.CreateContext();
        var count = await context.SosEvents.CountAsync(row => row.UserId == userId);

        Assert.Equal(3, count);
    }

    [Fact]
    public async Task Sos_events_require_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().PostAsync("/sos-events", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
