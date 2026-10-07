using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Safety;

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
            await notifications.NotifyAsync(sosEvent.Id, cancellationToken);
        }
    }
}
