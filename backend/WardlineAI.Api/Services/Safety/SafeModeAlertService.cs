using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Safety;

// Records the inactivity alert and hands delivery to the same queue the SOS
// button uses, so a slow or retrying email provider cannot hold up the sweep
// (and with it every other user's alert).
public sealed class SafeModeAlertService(
    WardlineDbContext database,
    SosNotificationQueue queue,
    TimeProvider clock) : IAlertService
{
    public async Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // Only the contacts the person designated for Safe Mode are alerted.
        var hasDesignatedContact = await database.SafeModeContacts
            .AnyAsync(designated => designated.SafeModeStatus.UserId == userId, cancellationToken);

        var sosEvent = new SosEvent
        {
            UserId = userId,
            Status = SosEventStatuses.Triggered,
            Details = SosEventSources.SafeModeInactivity,
            TriggeredAt = clock.GetUtcNow(),
            NotificationStatus = hasDesignatedContact
                ? SosNotificationStatuses.Pending
                : SosNotificationStatuses.NotApplicable,
        };

        database.SosEvents.Add(sosEvent);
        await database.SaveChangesAsync(cancellationToken);

        // A full queue drops the event (and logs it); record that honestly
        // instead of leaving it "pending" forever.
        if (hasDesignatedContact && !queue.Enqueue(sosEvent.Id))
        {
            sosEvent.NotificationStatus = SosNotificationStatuses.Failed;
            await database.SaveChangesAsync(cancellationToken);
        }
    }
}
