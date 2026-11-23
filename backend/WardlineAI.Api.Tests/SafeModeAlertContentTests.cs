using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// What a contact is told, and who is told, when the Safe Mode silence check or
// the SOS button fires.
[Collection(nameof(PostgresCollection))]
public class SafeModeAlertContentTests(PostgresFixture fixture)
{
    private const double Latitude = 42.6977;
    private const double Longitude = 23.3217;

    [Fact]
    public async Task The_inactivity_email_is_bulgarian_names_the_contact_and_never_mentions_the_sos_button()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var maria = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        await ActivateAsync(person.Client, [maria.Id], 45);
        await GoQuietAsync(factory, person.UserId, minutes: 60);

        var message = Assert.Single(email.Messages);

        Assert.Equal("maria@example.com", message.Address);
        Assert.Contains("Здравейте, Мария,", message.Body);
        Assert.Contains("ви е посочил като доверен контакт в WardlineAI", message.Body);
        Assert.Contains("не е показвал активност от 45 минути", message.Body);
        Assert.DoesNotContain("SOS", message.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SOS", message.Subject, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("has triggered", message.Body);
    }

    [Fact]
    public async Task The_inactivity_email_carries_the_last_known_location_and_when_it_was_recorded()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        await ActivateAsync(person.Client, [contact.Id], 15);
        await PingLocationAsync(person.Client);

        var recordedAt = await StoredLocationTimeAsync(person.UserId);
        await GoQuietAsync(factory, person.UserId, minutes: 30);

        var body = Assert.Single(email.Messages).Body;

        Assert.Contains("mlat=42.697700&mlon=23.321700", body);
        Assert.Contains("https://www.openstreetmap.org/", body);
        Assert.Contains($"Записано на {recordedAt.UtcDateTime:dd.MM.yyyy HH:mm} UTC", body);
        Assert.Contains("не е непременно текущото", body);
    }

    [Fact]
    public async Task No_location_is_mentioned_when_none_is_stored()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        await ActivateAsync(person.Client, [contact.Id], 15);
        await GoQuietAsync(factory, person.UserId, minutes: 30);

        var body = Assert.Single(email.Messages).Body;

        Assert.DoesNotContain("openstreetmap", body);
        Assert.DoesNotContain("местоположение", body);
    }

    [Fact]
    public async Task The_sos_button_keeps_its_own_text_and_adds_the_location_only_while_safe_mode_is_active()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        // Safe Mode never used: no location exists, so the SOS text has none.
        await TriggerSosAndDeliverAsync(factory, person.Client);

        var plain = email.Messages[0];
        Assert.Contains("has triggered their SOS button", plain.Body);
        Assert.DoesNotContain("openstreetmap", plain.Body);

        // Safe Mode on with a stored location: it is appended.
        await ActivateAsync(person.Client, [contact.Id], 15);
        await PingLocationAsync(person.Client);
        await TriggerSosAndDeliverAsync(factory, person.Client);

        var withLocation = email.Messages[1];
        Assert.Contains("has triggered their SOS button", withLocation.Body);
        Assert.Contains("mlat=42.697700&mlon=23.321700", withLocation.Body);

        // Safe Mode off deletes the location, so a later SOS carries none.
        await person.Client.PostAsync("/safe-mode/deactivate", null);
        await TriggerSosAndDeliverAsync(factory, person.Client);

        Assert.DoesNotContain("openstreetmap", email.Messages[2].Body);
    }

    [Fact]
    public async Task Inactivity_alerts_go_only_to_the_designated_contacts_but_the_sos_button_reaches_everyone()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var designated = await CreateContactAsync(person.Client, "Мария", "designated@example.com");
        await CreateContactAsync(person.Client, "Петър", "other@example.com");

        await ActivateAsync(person.Client, [designated.Id], 15);
        await GoQuietAsync(factory, person.UserId, minutes: 30);

        Assert.Equal(["designated@example.com"], email.RecipientAddresses);

        await TriggerSosAndDeliverAsync(factory, person.Client);

        Assert.Equal(
            ["designated@example.com", "designated@example.com", "other@example.com"],
            email.RecipientAddresses.Order().ToList());
    }

    [Fact]
    public async Task The_sweep_only_queues_the_alert_and_a_second_sweep_does_not_queue_another()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        await ActivateAsync(person.Client, [contact.Id], 15);
        await BackdateAsync(person.UserId, 30);

        Assert.Equal(1, await SweepAsync(factory));
        Assert.Equal(0, await SweepAsync(factory));
        Assert.Equal(0, await SweepAsync(factory));

        // Nothing was sent by the sweep itself: delivery belongs to the queue
        // worker, so a retrying provider cannot hold the sweep up.
        Assert.Empty(email.Messages);

        await using var context = fixture.CreateContext();
        var events = await context.SosEvents
            .Where(row => row.UserId == person.UserId && row.Details == SosEventSources.SafeModeInactivity)
            .ToListAsync();

        var queued = Assert.Single(events);
        Assert.Equal(SosNotificationStatuses.Pending, queued.NotificationStatus);
    }

    [Fact]
    public async Task An_alert_the_full_queue_drops_is_recorded_as_failed_not_left_pending()
    {
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            configurationOverrides: new Dictionary<string, string?> { ["SosNotification:QueueCapacity"] = "1" });

        var first = await StartAsync(factory);
        var second = await StartAsync(factory);

        foreach (var person in new[] { first, second })
        {
            var contact = await CreateContactAsync(person.Client, "Мария", "m@example.com");
            await ActivateAsync(person.Client, [contact.Id], 15);
            await BackdateAsync(person.UserId, 30);
        }

        Assert.Equal(2, await SweepAsync(factory));

        await using var context = fixture.CreateContext();
        var statuses = await context.SosEvents
            .Where(row => row.Details == SosEventSources.SafeModeInactivity
                && (row.UserId == first.UserId || row.UserId == second.UserId))
            .Select(row => row.NotificationStatus)
            .ToListAsync();

        Assert.Equal(
            [SosNotificationStatuses.Failed, SosNotificationStatuses.Pending],
            statuses.Order().ToList());
    }

    [Fact]
    public async Task The_minimum_threshold_defaults_to_fifteen_minutes_and_clamps_a_shorter_request()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", null);

        var before = await person.Client.GetFromJsonAsync<SafeModeStatusResponse>("/safe-mode");
        Assert.Equal(15, before!.MinInactivityThresholdMinutes);

        var activated = await ActivateRawAsync(person.Client, [contact.Id], 5);
        var status = await activated.Content.ReadFromJsonAsync<SafeModeStatusResponse>();

        Assert.Equal(15, status!.InactivityThresholdMinutes);
        Assert.Equal(15, status.MinInactivityThresholdMinutes);
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData("15", 15)]
    public async Task The_minimum_can_be_overridden_by_configuration(string configured, int expected)
    {
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            configurationOverrides: new Dictionary<string, string?>
            {
                ["SafeMode:MinInactivityThresholdMinutes"] = configured,
            });
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", null);

        var response = await ActivateRawAsync(person.Client, [contact.Id], 20);
        var status = await response.Content.ReadFromJsonAsync<SafeModeStatusResponse>();

        Assert.Equal(expected, status!.MinInactivityThresholdMinutes);
        Assert.Equal(Math.Max(20, expected), status.InactivityThresholdMinutes);
    }

    [Fact]
    public async Task A_threshold_stored_below_the_current_minimum_does_not_alert_sooner_than_the_minimum()
    {
        var email = new ScriptedEmailSender(EmailSendResult.Delivered);
        using var factory = Factory(email);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", "maria@example.com");

        await ActivateAsync(person.Client, [contact.Id], 15);

        await using (var context = fixture.CreateContext())
        {
            var status = await context.SafeModeStatuses.SingleAsync(s => s.UserId == person.UserId);
            status.InactivityThresholdMinutes = 5;
            await context.SaveChangesAsync();
        }

        await BackdateAsync(person.UserId, 10);
        Assert.Equal(0, await SweepAsync(factory));

        await BackdateAsync(person.UserId, 20);
        Assert.Equal(1, await SweepAsync(factory));
    }

    [Fact]
    public async Task Turning_safe_mode_off_deletes_the_location_and_stops_accepting_new_ones()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);
        var person = await StartAsync(factory);
        var contact = await CreateContactAsync(person.Client, "Мария", null);

        await ActivateAsync(person.Client, [contact.Id], 15);
        await PingLocationAsync(person.Client);

        await using (var context = fixture.CreateContext())
        {
            Assert.Equal(1, await context.SafeModeLocations.CountAsync(l => l.UserId == person.UserId));
        }

        await person.Client.PostAsync("/safe-mode/deactivate", null);

        await using (var context = fixture.CreateContext())
        {
            Assert.Equal(0, await context.SafeModeLocations.CountAsync(l => l.UserId == person.UserId));
        }

        var refused = await person.Client.PostAsJsonAsync(
            "/safe-mode/location", new { latitude = Latitude, longitude = Longitude });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, refused.StatusCode);

        await using var after = fixture.CreateContext();
        Assert.Equal(0, await after.SafeModeLocations.CountAsync(l => l.UserId == person.UserId));
    }

    // ----- helpers -----

    private WardlineApiFactory Factory(IEmailSender email) =>
        new(connectionString: fixture.ConnectionString, emailSender: email);

    private sealed record Person(HttpClient Client, Guid UserId);

    private static async Task<Person> StartAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return new Person(client, Guid.Parse(profile!.UserId));
    }

    private static async Task<TrustedContactResponse> CreateContactAsync(HttpClient client, string name, string? email)
    {
        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name, phoneNumber = "555-0100", email });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<TrustedContactResponse>())!;
    }

    private static async Task ActivateAsync(HttpClient client, string[] contactIds, int minutes) =>
        (await ActivateRawAsync(client, contactIds, minutes)).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> ActivateRawAsync(HttpClient client, string[] contactIds, int minutes) =>
        client.PostAsJsonAsync(
            "/safe-mode/activate",
            new { trustedContactIds = contactIds, inactivityThresholdMinutes = minutes });

    private static async Task PingLocationAsync(HttpClient client) =>
        (await client.PostAsJsonAsync("/safe-mode/location", new { latitude = Latitude, longitude = Longitude }))
        .EnsureSuccessStatusCode();

    private async Task<DateTimeOffset> StoredLocationTimeAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        return (await context.SafeModeLocations.SingleAsync(l => l.UserId == userId)).RecordedAt;
    }

    private async Task BackdateAsync(Guid userId, int minutes)
    {
        await using var context = fixture.CreateContext();

        var status = await context.SafeModeStatuses.SingleAsync(s => s.UserId == userId);
        status.LastActivityAt = DateTimeOffset.UtcNow.AddMinutes(-minutes);
        await context.SaveChangesAsync();
    }

    private static async Task<int> SweepAsync(WardlineApiFactory factory)
    {
        factory.CreateClient();

        return await factory.Services.GetRequiredService<SafeModeInactivityCheckJob>().RunOnceAsync();
    }

    // Sweep, then run what the SOS worker would run for the queued event.
    private async Task GoQuietAsync(WardlineApiFactory factory, Guid userId, int minutes)
    {
        await BackdateAsync(userId, minutes);
        Assert.Equal(1, await SweepAsync(factory));

        await using var context = fixture.CreateContext();
        var eventId = await context.SosEvents
            .Where(row => row.UserId == userId && row.Details == SosEventSources.SafeModeInactivity)
            .Select(row => row.Id)
            .SingleAsync();

        await DeliverAsync(factory, eventId);
    }

    private static async Task TriggerSosAndDeliverAsync(WardlineApiFactory factory, HttpClient client)
    {
        var response = await client.PostAsync("/sos-events", null);
        response.EnsureSuccessStatusCode();

        var sos = await response.Content.ReadFromJsonAsync<SosEventResponse>();

        await DeliverAsync(factory, Guid.Parse(sos!.Id));
    }

    private static async Task DeliverAsync(WardlineApiFactory factory, Guid eventId)
    {
        factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SosNotificationService>().NotifyAsync(eventId);
    }
}
