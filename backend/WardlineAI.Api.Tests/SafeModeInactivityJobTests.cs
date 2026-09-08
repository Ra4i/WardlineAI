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

    // ---- Helpers ------------------------------------------------------------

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
