using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Safety;

public sealed class SosNotificationService(
    WardlineDbContext database,
    IEncryptionService encryption,
    ISmsSender sms,
    IEmailSender email,
    IOptions<SosNotificationOptions> options,
    TimeProvider clock,
    ILogger<SosNotificationService> logger)
{
    private readonly SosNotificationOptions _options = options.Value;

    public async Task NotifyAsync(Guid sosEventId, CancellationToken cancellationToken = default)
    {
        var sosEvent = await database.SosEvents
            .FirstOrDefaultAsync(candidate => candidate.Id == sosEventId, cancellationToken);

        if (sosEvent is null)
        {
            return;
        }

        var isInactivity = sosEvent.Details == SosEventSources.SafeModeInactivity;

        var status = await database.SafeModeStatuses
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.UserId == sosEvent.UserId, cancellationToken);

        // The SOS button reaches every trusted contact. The inactivity check
        // reaches only the ones the person designated for Safe Mode.
        var contacts = isInactivity
            ? await database.SafeModeContacts
                .Where(designated => designated.SafeModeStatus.UserId == sosEvent.UserId)
                .Select(designated => designated.TrustedContact)
                .OrderBy(contact => contact.Priority)
                .ToListAsync(cancellationToken)
            : await database.TrustedContacts
                .Where(contact => contact.UserId == sosEvent.UserId)
                .OrderBy(contact => contact.Priority)
                .ToListAsync(cancellationToken);

        if (contacts.Count == 0)
        {
            sosEvent.NotificationStatus = SosNotificationStatuses.NotApplicable;
            await database.SaveChangesAsync(cancellationToken);

            return;
        }

        // A location is shared only while Safe Mode is on and one is stored.
        // Turning Safe Mode off deletes it, so nothing stale can be sent.
        var location = status is { IsActive: true }
            ? await LoadLocationAsync(sosEvent.UserId, cancellationToken)
            : null;

        // Every contact is tried even after one succeeds: an SOS should reach
        // as many people as possible, and "Sent" only needs one delivery.
        var anySucceeded = false;
        var totalAttempts = 0;

        foreach (var contact in contacts)
        {
            var (succeeded, attempts) = await NotifyContactAsync(
                contact,
                name => isInactivity
                    ? SafetyAlertMessages.Inactivity(name, status?.InactivityThresholdMinutes ?? 0, location)
                    : SafetyAlertMessages.Sos(location),
                cancellationToken);

            totalAttempts += attempts;
            anySucceeded |= succeeded;
        }

        sosEvent.NotificationStatus = anySucceeded ? SosNotificationStatuses.Sent : SosNotificationStatuses.Failed;
        sosEvent.NotificationAttempts = totalAttempts;

        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<AlertLocation?> LoadLocationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var stored = await database.SafeModeLocations
            .AsNoTracking()
            .FirstOrDefaultAsync(location => location.UserId == userId, cancellationToken);

        return stored is null
            ? null
            : new AlertLocation(
                double.Parse(encryption.Decrypt(stored.EncryptedLatitude), CultureInfo.InvariantCulture),
                double.Parse(encryption.Decrypt(stored.EncryptedLongitude), CultureInfo.InvariantCulture),
                stored.RecordedAt);
    }

    private async Task<(bool Succeeded, int Attempts)> NotifyContactAsync(
        TrustedContact contact, Func<string, AlertMessage> compose, CancellationToken cancellationToken)
    {
        var phoneNumber = encryption.Decrypt(contact.EncryptedPhoneNumber);
        var emailAddress = contact.EncryptedEmail is null ? null : encryption.Decrypt(contact.EncryptedEmail);

        var message = compose(encryption.Decrypt(contact.EncryptedName));

        var attempts = 0;

        // Email goes first: it is the only channel with a real provider today.
        // A channel whose sender is only the logging stub is skipped, not retried.
        if (emailAddress is not null && email.IsConfigured)
        {
            var (sent, used) = await SendWithRetriesAsync(
                () => email.SendAsync(emailAddress, message.Subject, message.Body, cancellationToken),
                "email",
                cancellationToken);

            attempts += used;

            if (sent)
            {
                return (true, attempts);
            }
        }

        if (sms.IsConfigured)
        {
            var (sent, used) = await SendWithRetriesAsync(
                async () => await sms.SendAsync(phoneNumber, message.Body, cancellationToken)
                    ? EmailSendResult.Delivered
                    : EmailSendResult.Retryable,
                "SMS",
                cancellationToken);

            attempts += used;

            if (sent)
            {
                return (true, attempts);
            }
        }

        if (attempts == 0)
        {
            logger.LogWarning(
                "An SOS alert could not be sent: no delivery channel is configured for the contact "
                + "(set Email:ApiKey, and give the contact an email).");
        }

        return (false, attempts);
    }

    private async Task<(bool Succeeded, int Attempts)> SendWithRetriesAsync(
        Func<Task<EmailSendResult>> send, string channel, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            switch (await TrySendAsync(send, channel, attempt))
            {
                case EmailSendResult.Delivered:
                    return (true, attempt);

                // The provider refused the request itself; trying again cannot
                // help and would only spend its quota.
                case EmailSendResult.Permanent:
                    return (false, attempt);
            }

            if (attempt < _options.MaxAttempts)
            {
                await Task.Delay(Backoff(attempt), clock, cancellationToken);
            }
        }

        return (false, _options.MaxAttempts);
    }

    private async Task<EmailSendResult> TrySendAsync(
        Func<Task<EmailSendResult>> send, string channel, int attempt)
    {
        try
        {
            return await send();
        }
        catch (Exception exception)
        {
            // A throwing provider must not abort the remaining contacts.
            logger.LogWarning(exception, "SOS {Channel} attempt {Attempt} threw.", channel, attempt);

            return EmailSendResult.Retryable;
        }
    }

    private TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(_options.InitialBackoffSeconds * Math.Pow(_options.BackoffMultiplier, attempt - 1));
}
