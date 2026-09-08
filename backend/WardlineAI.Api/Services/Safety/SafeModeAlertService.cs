using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Safety;

// The real implementation behind IAlertService's seam — see that interface
// for why SafeModeInactivityService itself never needed to change. An
// inactivity breach becomes its own sos_events row (Details records where it
// actually came from) so it goes through exactly the tracked-delivery path a
// person pressing the SOS button does: ISmsSender/IEmailSender through
// SosNotificationService, with sos_events.NotificationStatus as the one
// honest record of "did we actually try to reach someone." An inactivity
// alert and an SOS alert are the same fact — someone may need checking on —
// so they share the same audit trail rather than each keeping their own.
public sealed class SafeModeAlertService(
    WardlineDbContext database,
    SosNotificationService notifications,
    TimeProvider clock) : IAlertService
{
    public async Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var hasTrustedContact = await database.TrustedContacts
            .AnyAsync(contact => contact.UserId == userId, cancellationToken);

        var sosEvent = new SosEvent
        {
            UserId = userId,
            Status = SosEventStatuses.Triggered,
            Details = SosEventSources.SafeModeInactivity,
            TriggeredAt = clock.GetUtcNow(),
            NotificationStatus = hasTrustedContact
                ? SosNotificationStatuses.Pending
                : SosNotificationStatuses.NotApplicable,
        };

        database.SosEvents.Add(sosEvent);
        await database.SaveChangesAsync(cancellationToken);

        if (hasTrustedContact)
        {
            // Awaited directly, unlike SosEventsController's fire-and-forget
            // enqueue: this call is already off the inactivity sweep's own
            // background loop, not a request a person is waiting on, so
            // there is no request path here that delivery would slow down.
            await notifications.NotifyAsync(sosEvent.Id, cancellationToken);
        }
    }
}
