using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// TASK-033's third walk: the most safety-critical path in the app, run
// against the real controllers, the real notification service and a real
// Postgres — see SosEventsController's own header for why the request and
// delivery are deliberately two separate things, which is exactly what these
// two scenarios each prove one half of.
//
// Real Phase 1-9 code throughout: nothing here is faked except the outbound
// SMS/email provider — the one genuinely external system this path touches —
// via ScriptedSmsSender/ScriptedEmailSender, the same fakes
// SosNotificationServiceTests uses. There is no AI service call anywhere in
// this path, so AiServiceFixture is not needed here.
[Collection(nameof(EndToEndCollection))]
public class SosPathEndToEndTests(PostgresFixture postgres)
{
    // ---- A fresh account, nothing configured ---------------------------------

    [Fact]
    public async Task A_zero_setup_account_gets_crisis_resources_and_a_logged_trigger()
    {
        using var factory = new WardlineApiFactory(connectionString: postgres.ConnectionString);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        // TASK-024's own guarantee: crisis resources are reachable before
        // anything else is set up.
        var resourcesResponse = await client.GetAsync("/crisis-resources");
        Assert.Equal(HttpStatusCode.OK, resourcesResponse.StatusCode);

        var resources = await resourcesResponse.Content.ReadFromJsonAsync<List<CrisisResourceResponse>>();
        Assert.NotNull(resources);
        Assert.NotEmpty(resources);

        var sosResponse = await client.PostAsync("/sos-events", null);
        Assert.Equal(HttpStatusCode.Created, sosResponse.StatusCode);

        var sos = await sosResponse.Content.ReadFromJsonAsync<SosEventResponse>();
        Assert.NotNull(sos);
        Assert.False(sos.ContactNotified);
        Assert.Equal(SosNotificationStatuses.NotApplicable, sos.NotificationStatus);

        await using var context = postgres.CreateContext();
        var stored = await context.SosEvents.SingleAsync(row => row.UserId == userId);

        Assert.Equal(SosEventStatuses.Triggered, stored.Status);
        Assert.Equal(SosNotificationStatuses.NotApplicable, stored.NotificationStatus);
    }

    // ---- An account with a configured trusted contact ------------------------

    [Fact]
    public async Task A_configured_trusted_contact_is_actually_notified()
    {
        var sms = ScriptedSmsSender.AlwaysSucceeds();
        using var factory = new WardlineApiFactory(connectionString: postgres.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);

        var contactResponse = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Мама", phoneNumber = "+359888000000" });
        contactResponse.EnsureSuccessStatusCode();

        var sosResponse = await client.PostAsync("/sos-events", null);
        Assert.Equal(HttpStatusCode.Created, sosResponse.StatusCode);

        var sos = await sosResponse.Content.ReadFromJsonAsync<SosEventResponse>();
        Assert.NotNull(sos);

        // The request already succeeded, and already says a contact exists to
        // notify — before any actual delivery attempt has run.
        Assert.Equal(SosNotificationStatuses.Pending, sos.NotificationStatus);

        // The background worker's own job, driven directly here — the same
        // reasoning SosNotificationServiceTests and ProgressRollupTests both
        // use for their own background work: this is the real code path a
        // timer would otherwise take, without a timer in the test to race.
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<SosNotificationService>()
                .NotifyAsync(Guid.Parse(sos.Id));
        }

        Assert.Equal(1, sms.Attempts);
        Assert.Contains("+359888000000", sms.RecipientNumbers);

        await using var context = postgres.CreateContext();
        var stored = await context.SosEvents.SingleAsync(row => row.Id == Guid.Parse(sos.Id));

        // sos_events reflects the notification attempt: sent, and the
        // attempt actually counted.
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.True(stored.NotificationAttempts >= 1);
    }

    // ---- Helpers ------------------------------------------------------------

    private static async Task<Guid> UserIdAsync(HttpClient client)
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
