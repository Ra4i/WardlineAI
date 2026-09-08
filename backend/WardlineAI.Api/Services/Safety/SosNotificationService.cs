using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Encryption;
using WardlineAI.Api.Services.Notifications;

namespace WardlineAI.Api.Services.Safety;

// Does the actual work of notifying an SOS event's trusted contacts, and
// records what happened on the event row — the sos_events.delivery_status
// TASK-025 asks for.
//
// Every designated contact is tried in priority order. SMS is the primary
// channel, retried up to MaxAttempts with a doubling backoff for transient
// failures; if it never succeeds and the contact also has an email on file,
// one email attempt follows as a fallback. The event is Sent the moment any
// contact is reached on any channel, Failed only once every contact and
// every channel is exhausted.
public sealed class SosNotificationService(
    WardlineDbContext database,
    IEncryptionService encryption,
    ISmsSender sms,
    IEmailSender email,
    IOptions<SosNotificationOptions> options,
    TimeProvider clock,
    ILogger<SosNotificationService> logger)
{
    private const string MessageBody =
        "This is an automated alert from WardlineAI: someone who lists you as a "
        + "trusted contact has triggered their SOS button. Please check on them.";

    private readonly SosNotificationOptions _options = options.Value;

    public async Task NotifyAsync(Guid sosEventId, CancellationToken cancellationToken = default)
    {
        var sosEvent = await database.SosEvents
            .FirstOrDefaultAsync(candidate => candidate.Id == sosEventId, cancellationToken);

        // Gone by the time the worker got to it — nothing left to update.
        if (sosEvent is null)
        {
            return;
        }

        var contacts = await database.TrustedContacts
            .Where(contact => contact.UserId == sosEvent.UserId)
            .OrderBy(contact => contact.Priority)
            .ToListAsync(cancellationToken);

        if (contacts.Count == 0)
        {
            sosEvent.NotificationStatus = SosNotificationStatuses.NotApplicable;
            await database.SaveChangesAsync(cancellationToken);

            return;
        }

        var anySucceeded = false;
        var totalAttempts = 0;

        foreach (var contact in contacts)
        {
            var (succeeded, attempts) = await NotifyContactAsync(contact, cancellationToken);

            totalAttempts += attempts;
            anySucceeded |= succeeded;
        }

        sosEvent.NotificationStatus = anySucceeded ? SosNotificationStatuses.Sent : SosNotificationStatuses.Failed;
        sosEvent.NotificationAttempts = totalAttempts;

        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<(bool Succeeded, int Attempts)> NotifyContactAsync(
        TrustedContact contact, CancellationToken cancellationToken)
    {
        var phoneNumber = encryption.Decrypt(contact.EncryptedPhoneNumber);
        var emailAddress = contact.EncryptedEmail is null ? null : encryption.Decrypt(contact.EncryptedEmail);

        var attempts = 0;

        for (var attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            attempts = attempt;

            if (await TrySendAsync(() => sms.SendAsync(phoneNumber, MessageBody, cancellationToken), "SMS", attempt))
            {
                return (true, attempts);
            }

            // No backoff after the last attempt — nothing left to wait for.
            if (attempt < _options.MaxAttempts)
            {
                await Task.Delay(Backoff(attempt), clock, cancellationToken);
            }
        }

        // SMS exhausted. One email attempt as a fallback, if there is
        // somewhere to send it — not retried further, since a contact is
        // either reachable at all or the notification path has done what it
        // reasonably can for them.
        if (emailAddress is not null)
        {
            attempts++;

            if (await TrySendAsync(
                    () => email.SendAsync(emailAddress, "WardlineAI SOS alert", MessageBody, cancellationToken),
                    "email",
                    attempts))
            {
                return (true, attempts);
            }
        }

        return (false, attempts);
    }

    // A failed attempt is a fact to record, not a fault to propagate — a
    // provider outage on one contact's channel must never stop the loop from
    // reaching the next contact, or from writing NotificationStatus at all.
    private async Task<bool> TrySendAsync(Func<Task<bool>> send, string channel, int attempt)
    {
        try
        {
            return await send();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "SOS {Channel} attempt {Attempt} threw.", channel, attempt);

            return false;
        }
    }

    private TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(_options.InitialBackoffSeconds * Math.Pow(_options.BackoffMultiplier, attempt - 1));
}
