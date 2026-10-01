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
    private const string MessageBody =
        "This is an automated alert from WardlineAI: someone who lists you as a "
        + "trusted contact has triggered their SOS button. Please check on them.";

    private readonly SosNotificationOptions _options = options.Value;

    public async Task NotifyAsync(Guid sosEventId, CancellationToken cancellationToken = default)
    {
        var sosEvent = await database.SosEvents
            .FirstOrDefaultAsync(candidate => candidate.Id == sosEventId, cancellationToken);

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

        // Every contact is tried even after one succeeds: an SOS should reach
        // as many people as possible, and "Sent" only needs one delivery.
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

            if (attempt < _options.MaxAttempts)
            {
                await Task.Delay(Backoff(attempt), clock, cancellationToken);
            }
        }

        // Email is a last resort after SMS retries are exhausted, and gets a
        // single attempt.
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

    private async Task<bool> TrySendAsync(Func<Task<bool>> send, string channel, int attempt)
    {
        try
        {
            return await send();
        }
        catch (Exception exception)
        {
            // A throwing provider must not abort the remaining contacts.
            logger.LogWarning(exception, "SOS {Channel} attempt {Attempt} threw.", channel, attempt);

            return false;
        }
    }

    private TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(_options.InitialBackoffSeconds * Math.Pow(_options.BackoffMultiplier, attempt - 1));
}
