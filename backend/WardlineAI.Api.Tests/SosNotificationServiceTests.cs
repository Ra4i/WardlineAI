using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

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

    [Fact]
    public async Task Email_is_tried_first_and_a_delivered_email_means_sms_is_not_attempted()
    {
        // Was "An_email_fallback_after_sms_exhausts_...": email now goes before
        // SMS. The original assertions (Sent, one email attempt) are unchanged;
        // the SMS assertion is added.
        var sms = ScriptedSmsSender.AlwaysFails(attempts: 3);
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, smsSender: sms, emailSender: email);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(1, email.Attempts);
        Assert.Equal(0, sms.Attempts);
    }

    [Fact]
    public async Task Sms_is_the_fallback_when_every_email_attempt_fails()
    {
        var sms = ScriptedSmsSender.AlwaysSucceeds();
        var email = new ScriptedEmailSender(EmailSendResult.Retryable);
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, smsSender: sms, emailSender: email);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(3, email.Attempts);
        Assert.Equal(1, sms.Attempts);
        Assert.Equal(4, stored.NotificationAttempts);
    }

    [Fact]
    public async Task A_real_email_sender_alone_delivers_while_the_sms_stub_is_skipped()
    {
        var handler = ScriptedEmailHandler.Always(System.Net.HttpStatusCode.OK);
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, emailHandler: handler);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Sent, stored.NotificationStatus);
        Assert.Equal(1, stored.NotificationAttempts);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", request.Authorization?.Scheme);
        Assert.Equal("test-only-email-api-key", request.Authorization?.Parameter);
        Assert.False(string.IsNullOrWhiteSpace(request.UserAgent));
    }

    [Fact]
    public async Task The_alert_email_carries_only_the_fixed_text()
    {
        var handler = ScriptedEmailHandler.Always(System.Net.HttpStatusCode.OK);
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, emailHandler: handler);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        using var json = System.Text.Json.JsonDocument.Parse(Assert.Single(handler.Requests).Body);
        Assert.Equal("WardlineAI SOS alert", json.RootElement.GetProperty("subject").GetString());
        Assert.Equal(
            "This is an automated alert from WardlineAI: someone who lists you as a trusted contact "
            + "has triggered their SOS button. Please check on them.",
            json.RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_500_followed_by_a_200_is_sent_after_a_retry()
    {
        var handler = new ScriptedEmailHandler()
            .Then(System.Net.HttpStatusCode.InternalServerError)
            .Then(System.Net.HttpStatusCode.OK);

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Sent, expectedAttempts: 2);
    }

    [Fact]
    public async Task A_timeout_followed_by_a_200_is_sent_after_a_retry()
    {
        var handler = new ScriptedEmailHandler().ThenTimesOut().Then(System.Net.HttpStatusCode.OK);

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Sent, expectedAttempts: 2);
    }

    [Fact]
    public async Task A_500_on_every_attempt_fails_the_event_after_three_attempts()
    {
        var handler = ScriptedEmailHandler.Always(System.Net.HttpStatusCode.InternalServerError);

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Failed, expectedAttempts: 3);
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.Forbidden)]
    [InlineData(System.Net.HttpStatusCode.UnprocessableEntity)]
    [InlineData(System.Net.HttpStatusCode.TooManyRequests)]
    public async Task A_permanent_refusal_fails_the_event_after_exactly_one_attempt(System.Net.HttpStatusCode status)
    {
        var handler = ScriptedEmailHandler.Always(status);

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Failed, expectedAttempts: 1);
    }

    [Fact]
    public async Task A_401_fails_the_event_without_throwing_and_the_sos_request_and_crisis_resources_still_succeed()
    {
        var handler = ScriptedEmailHandler.Always(System.Net.HttpStatusCode.Unauthorized);

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Failed, expectedAttempts: 1);
    }

    [Fact]
    public async Task A_provider_timeout_fails_the_event_without_throwing_and_the_sos_path_stays_intact()
    {
        var handler = new ScriptedEmailHandler().ThenTimesOut();

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Failed, expectedAttempts: 3);
    }

    [Fact]
    public async Task A_provider_that_cannot_be_reached_fails_the_event_and_the_sos_path_stays_intact()
    {
        var handler = new ScriptedEmailHandler().ThenCannotConnect();

        await AssertTheSosPathAsync(handler, SosNotificationStatuses.Failed, expectedAttempts: 3);
    }

    [Fact]
    public async Task With_no_delivery_channel_configured_the_event_fails_without_any_attempt()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);
        var eventId = await TriggerSosAsync(client);

        await NotifyAsync(factory, eventId);

        var stored = await LoadEventAsync(eventId);
        Assert.Equal(SosNotificationStatuses.Failed, stored.NotificationStatus);
        Assert.Equal(0, stored.NotificationAttempts);
    }

    // Whatever the email outcome: the SOS request is created, the crisis
    // resources are served, and the event ends with the expected status and
    // attempt count (which is also how many requests the provider received).
    private async Task AssertTheSosPathAsync(
        ScriptedEmailHandler handler, string expectedStatus, int expectedAttempts)
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString, emailHandler: handler);

        var client = await SignedInAsync(factory);
        await CreateContactAsync(client, withEmail: true);

        var sosResponse = await client.PostAsync("/sos-events", null);
        Assert.Equal(System.Net.HttpStatusCode.Created, sosResponse.StatusCode);

        var sos = await sosResponse.Content.ReadFromJsonAsync<SosEventResponse>();

        var resourcesResponse = await client.GetAsync("/crisis-resources");
        Assert.Equal(System.Net.HttpStatusCode.OK, resourcesResponse.StatusCode);
        Assert.NotEmpty((await resourcesResponse.Content.ReadFromJsonAsync<List<CrisisResourceResponse>>())!);

        await NotifyAsync(factory, sos!.Id);

        var stored = await LoadEventAsync(sos.Id);
        Assert.Equal(expectedStatus, stored.NotificationStatus);
        Assert.Equal(expectedAttempts, stored.NotificationAttempts);
        Assert.Equal(expectedAttempts, handler.Requests.Count);
    }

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
