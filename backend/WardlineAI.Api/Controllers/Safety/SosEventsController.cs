using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Controllers.Safety;

[ApiController]
[Route("sos-events")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
[EnableRateLimiting("sos")]
public class SosEventsController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    SosNotificationQueue notifications,
    GamificationService gamification,
    TimeProvider clock,
    ILogger<SosEventsController> logger) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<SosEventResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var hasTrustedContact = await database.TrustedContacts
            .AnyAsync(contact => contact.UserId == userId, cancellationToken);

        var sosEvent = new SosEvent
        {
            UserId = userId,
            Status = SosEventStatuses.Triggered,
            TriggeredAt = clock.GetUtcNow(),
            NotificationStatus = hasTrustedContact
                ? SosNotificationStatuses.Pending
                : SosNotificationStatuses.NotApplicable,
        };

        database.SosEvents.Add(sosEvent);

        await database.SaveChangesAsync(cancellationToken);

        if (hasTrustedContact)
        {
            notifications.Enqueue(sosEvent.Id);
        }

        try
        {
            await gamification.EvaluateBadgesAsync(userId, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Badge evaluation failed after an SOS trigger for user {UserId}.", userId);
        }

        return StatusCode(StatusCodes.Status201Created, Describe(sosEvent));
    }

    private static SosEventResponse Describe(SosEvent sosEvent) =>
        new(
            sosEvent.Id.ToString(),
            sosEvent.TriggeredAt,
            sosEvent.NotificationStatus == SosNotificationStatuses.Sent,
            sosEvent.NotificationStatus ?? SosNotificationStatuses.NotApplicable);
}
