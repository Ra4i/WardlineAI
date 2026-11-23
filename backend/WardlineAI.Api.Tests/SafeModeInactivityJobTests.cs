using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class SafeModeInactivityJobTests(PostgresFixture fixture)
{
    [Fact]
    public async Task A_session_that_has_gone_quiet_past_its_threshold_is_alerted_exactly_once()
    {
        var alerts = new SpyAlertService();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, alertService: alerts);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 15);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(30));

        var alerted = await SweepAsync(factory);

        Assert.Equal(1, alerted);
        Assert.Equal([userId], alerts.InactivityAlerts);

        var secondSweep = await SweepAsync(factory);

        Assert.Equal(0, secondSweep);
        Assert.Single(alerts.InactivityAlerts);
    }

    [Fact]
    public async Task A_session_still_within_its_threshold_is_not_alerted()
    {
        var alerts = new SpyAlertService();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, alertService: alerts);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 60);

        var alerted = await SweepAsync(factory);

        Assert.Equal(0, alerted);
        Assert.Empty(alerts.InactivityAlerts);
    }

    [Fact]
    public async Task An_inactive_safe_mode_session_is_never_alerted_no_matter_how_stale()
    {
        var alerts = new SpyAlertService();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, alertService: alerts);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 15);
        await BackdateLastActivityAsync(userId, TimeSpan.FromDays(1));
        await client.PostAsync("/safe-mode/deactivate", null);

        var alerted = await SweepAsync(factory);

        Assert.Equal(0, alerted);
        Assert.Empty(alerts.InactivityAlerts);
    }

    [Fact]
    public async Task Resumed_activity_after_an_alert_allows_a_later_breach_to_alert_again()
    {
        var alerts = new SpyAlertService();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, alertService: alerts);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 15);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(30));
        await SweepAsync(factory);

        Assert.Single(alerts.InactivityAlerts);

        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });

        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(30));
        var secondAlerted = await SweepAsync(factory);

        Assert.Equal(1, secondAlerted);
        Assert.Equal(2, alerts.InactivityAlerts.Count);
    }

    [Fact]
    public async Task A_breach_produces_a_tracked_delivery_attempt_rather_than_silence()
    {
        // A configured sender that fails: an unconfigured logging stub is now
        // skipped, so it would record no attempt at all.
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, smsSender: ScriptedSmsSender.AlwaysFails(attempts: 3));

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 15);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(30));

        var alerted = await SweepAsync(factory);
        Assert.Equal(1, alerted);

        await DeliverAsync(factory, userId);
        var sosEvent = await SosEventForBreachAsync(userId);

        Assert.Equal(SosEventSources.SafeModeInactivity, sosEvent.Details);
        Assert.Equal(SosNotificationStatuses.Failed, sosEvent.NotificationStatus);
        Assert.True(sosEvent.NotificationAttempts > 0);
    }

    [Fact]
    public async Task A_breach_actually_reaches_a_configured_contact_when_the_provider_accepts_it()
    {
        var sms = ScriptedSmsSender.AlwaysSucceeds();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 15);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(30));

        await SweepAsync(factory);

        // The sweep only queues the alert; the SOS worker delivers it.
        Assert.Equal(0, sms.Attempts);

        await DeliverAsync(factory, userId);
        var sosEvent = await SosEventForBreachAsync(userId);

        Assert.Equal(SosNotificationStatuses.Sent, sosEvent.NotificationStatus);
        Assert.Equal(1, sms.Attempts);
    }

    [Fact]
    public async Task A_breach_with_no_trusted_contact_is_not_applicable_rather_than_failed()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var client = await SignedInAsync(factory);
        var userId = await UserIdOfAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var alertService = scope.ServiceProvider.GetRequiredService<IAlertService>();
            await alertService.SendInactivityAlertAsync(userId);
        }

        var sosEvent = await SosEventForBreachAsync(userId);

        Assert.Equal(SosNotificationStatuses.NotApplicable, sosEvent.NotificationStatus);
        Assert.Equal(0, sosEvent.NotificationAttempts);
    }

    private static async Task DeliverAsync(WardlineApiFactory factory, Guid userId)
    {
        Guid eventId;

        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<WardlineAI.Api.Data.WardlineDbContext>();
            eventId = await database.SosEvents
                .Where(row => row.UserId == userId && row.Details == SosEventSources.SafeModeInactivity)
                .Select(row => row.Id)
                .SingleAsync();
        }

        using var notifyScope = factory.Services.CreateScope();
        await notifyScope.ServiceProvider.GetRequiredService<SosNotificationService>().NotifyAsync(eventId);
    }

    private async Task<SosEvent> SosEventForBreachAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        return await context.SosEvents.SingleAsync(row =>
            row.UserId == userId && row.Details == SosEventSources.SafeModeInactivity);
    }

    private async Task BackdateLastActivityAsync(Guid userId, TimeSpan ago)
    {
        await using var context = fixture.CreateContext();

        var status = await context.SafeModeStatuses.SingleAsync(s => s.UserId == userId);
        status.LastActivityAt = DateTimeOffset.UtcNow - ago;

        await context.SaveChangesAsync();
    }

    private static async Task<int> SweepAsync(WardlineApiFactory factory)
    {
        factory.CreateClient();

        return await factory.Services
            .GetRequiredService<SafeModeInactivityCheckJob>()
            .RunOnceAsync();
    }

    private static async Task<TrustedContactResponse> CreateContactAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Contact", phoneNumber = "555-0100" });

        return (await response.Content.ReadFromJsonAsync<TrustedContactResponse>())!;
    }

    private static async Task ActivateAsync(HttpClient client, string contactId, int thresholdMinutes)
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

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory)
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
