using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// The sweep is driven through RunOnceAsync rather than by waiting for the
// timer — the same arrangement TaskAdaptationTests uses for the nightly job.
// SafeModeOptions.Enabled is false in appsettings.Test.json, so nothing here
// races a real background loop.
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

        await ActivateAsync(client, contact.Id, thresholdMinutes: 5);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(10));

        var alerted = await SweepAsync(factory);

        Assert.Equal(1, alerted);
        Assert.Equal([userId], alerts.InactivityAlerts);

        // A second sweep before anything changes must not alert again — the
        // whole point of LastAlertSentAt.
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

        await ActivateAsync(client, contact.Id, thresholdMinutes: 5);
        await BackdateLastActivityAsync(userId, TimeSpan.FromDays(1));
        await client.PostAsync("/safe-mode/deactivate", null);

        var alerted = await SweepAsync(factory);

        Assert.Equal(0, alerted);
        Assert.Empty(alerts.InactivityAlerts);
    }

    // Activity resuming after an alert clears the "already alerted" flag, so a
    // second breach of the same session is not silently swallowed forever.
    [Fact]
    public async Task Resumed_activity_after_an_alert_allows_a_later_breach_to_alert_again()
    {
        var alerts = new SpyAlertService();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, alertService: alerts);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 5);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(10));
        await SweepAsync(factory);

        Assert.Single(alerts.InactivityAlerts);

        // Activity resumes...
        await client.PostAsJsonAsync("/safe-mode/location", new { latitude = 1.0, longitude = 1.0 });

        // ...then goes quiet again.
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(10));
        var secondAlerted = await SweepAsync(factory);

        Assert.Equal(1, secondAlerted);
        Assert.Equal(2, alerts.InactivityAlerts.Count);
    }

    // ---- Real delivery, not just the seam being called -----------------------
    //
    // The tests above drive the sweep with a SpyAlertService, which is the
    // right tool for proving SafeModeInactivityService's own gating logic
    // (exactly once, never while inactive, resets on resumed activity) in
    // isolation. These two use the real, DI-registered IAlertService —
    // SafeModeAlertService — to prove a breach actually reaches the same
    // tracked SMS/email path SOS notifications use, rather than the log-only
    // dead end this replaced.

    [Fact]
    public async Task A_breach_produces_a_tracked_delivery_attempt_rather_than_silence()
    {
        // No alertService/smsSender override: the real SafeModeAlertService
        // and the real LoggingSmsSender/LoggingEmailSender, exactly as
        // production has them wired until a provider is chosen — see those
        // classes for why they honestly report failure rather than
        // pretending to send.
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var client = await SignedInAsync(factory);
        var contact = await CreateContactAsync(client);
        var userId = await UserIdOfAsync(client);

        await ActivateAsync(client, contact.Id, thresholdMinutes: 5);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(10));

        var alerted = await SweepAsync(factory);
        Assert.Equal(1, alerted);

        var sosEvent = await SosEventForBreachAsync(userId);

        // A real, honestly-tracked attempt — not the silent log line the
        // stub left behind. LoggingSmsSender/LoggingEmailSender both report
        // failure, so the aggregate status is Failed rather than Sent, but
        // Failed is the truth about an attempt that happened, not an absence
        // of one.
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

        await ActivateAsync(client, contact.Id, thresholdMinutes: 5);
        await BackdateLastActivityAsync(userId, TimeSpan.FromMinutes(10));

        await SweepAsync(factory);

        var sosEvent = await SosEventForBreachAsync(userId);

        Assert.Equal(SosNotificationStatuses.Sent, sosEvent.NotificationStatus);
        Assert.Equal(1, sms.Attempts);
    }

    // No trusted contact at all: the same NotApplicable rule
    // SosEventsController applies to a manual SOS press applies here too —
    // nothing to notify is not a delivery failure.
    // Safe Mode activation itself requires at least one trusted contact (see
    // SafeModeEndpointTests.Activating_requires_at_least_one_trusted_contact),
    // so this case cannot arise through the HTTP endpoints — it is exercised
    // by calling SafeModeAlertService directly, the same way a breach found
    // by the real sweep would.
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

    // ---- Helpers ------------------------------------------------------------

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
