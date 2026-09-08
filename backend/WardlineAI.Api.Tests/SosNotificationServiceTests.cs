using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// TASK-025's own three scenarios: a mocked provider that succeeds, one that
// fails transiently and then succeeds on retry, and one that fails
// permanently — each asserted against sos_events.delivery_status, and each
// alongside proof that the SOS request itself already succeeded regardless
// (TASK-024's guarantee, which TASK-025 must not weaken).
//
// Driven through SosNotificationService.NotifyAsync directly rather than by
// waiting for the queue's background worker — the same reasoning
// TaskAdaptationTests drives DailyTaskAdaptationJob.RunOnceAsync: it is the
// same code path the worker takes, without a timer in it to race.
[Collection(nameof(PostgresCollection))]
public class SosNotificationServiceTests(PostgresFixture fixture)
{
    [Fact]
    public async Task A_provider_that_succeeds_marks_the_event_sent()
    {
        var sms = ScriptedSmsSender.AlwaysSucceeds();
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(1, sms.Attempts);
    }

    [Fact]
    public async Task A_transient_failure_that_recovers_on_retry_still_marks_the_event_sent()
    {
        var sms = ScriptedSmsSender.FailsThenSucceeds(failuresBeforeSuccess: 2);
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(3, sms.Attempts);
        Assert.Equal(3, stored.NotificationAttempts);
    }

    [Fact]
    public async Task A_permanent_failure_across_every_attempt_marks_the_event_failed()
    {
        var sms = ScriptedSmsSender.AlwaysFails(attempts: 3);
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: false);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Failed, stored.NotificationStatus);
        Assert.Equal(3, sms.Attempts);
    }

    // The email fallback: SMS exhausted, but the contact also has an email —
    // the event still ends up Sent.
    [Fact]
    public async Task An_email_fallback_after_sms_exhausts_still_reaches_the_contact()
    {
        var sms = ScriptedSmsSender.AlwaysFails(attempts: 3);
        var email = new ScriptedEmailSender(result: true);
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, smsSender: sms, emailSender: email);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(1, email.Attempts);
    }

    // No trusted contact at all: TASK-024's "must still show crisis
    // resources with no trusted contact" reflected on the event row.
    [Fact]
    public async Task No_trusted_contact_marks_the_event_not_applicable()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var client = await SignedInAsync(factory);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.NotApplicable, stored.NotificationStatus);
    }

    // TASK-025's other rule, restated: the SOS request itself already
    // returned 201 before any of the above ran — asserted directly, not
    // inferred from the notification outcome.
    [Fact]
    public async Task The_sos_request_succeeds_even_though_every_delivery_attempt_will_fail()
    {
        var sms = ScriptedSmsSender.AlwaysFails(attempts: 3);
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, smsSender: sms);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: false);

        var response = await client.PostAsync("/sos-events", null);

        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<SosEventResponse>();
        Assert.False(body!.ContactNotified);
        Assert.Equal(SosNotificationStatuses.Pending, body.NotificationStatus);
    }

    // ---- Helpers ------------------------------------------------------------

    private async Task<SosEvent> LoadEventAsync(string eventId)
    {
        await using var context = fixture.CreateContext();

        return await context.SosEvents.SingleAsync(row => row.Id == Guid.Parse(eventId));
    }

    private static async Task NotifyAsync(WardlineApiFactory factory, string eventId)
    {
        factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var notifications = scope.ServiceProvider.GetRequiredService<SosNotificationService>();

        await notifications.NotifyAsync(Guid.Parse(eventId));
    }

    private static async Task<string> TriggerSosAsync(HttpClient client)
    {
        var response = await client.PostAsync("/sos-events", null);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<SosEventResponse>();

        return body!.Id;
    }

    private static async Task CreateContactAsync(HttpClient client, bool withEmail = true)
    {
        var response = await client.PostAsJsonAsync(
            "/trusted-contacts",
            new { name = "Contact", phoneNumber = "555-0100", email = withEmail ? "contact@example.com" : null });

        response.EnsureSuccessStatusCode();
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
