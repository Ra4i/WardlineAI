using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Gamification;
using WardlineAI.Api.Services.Safety;

namespace WardlineAI.Api.Controllers.Safety;

// Logs every SOS trigger for auditability, and starts notifying a trusted
// contact if one exists — see TASK-024's own rule, restated as plainly as
// possible: this request must be fast and it must never fail because
// notification delivery did.
//
// The row is written and this returns before anything about delivery is
// known. SosNotificationQueue is what makes that true: enqueueing costs a
// channel write, and SosNotificationWorker does the actual sending — with
// its bounded retries and provider calls — afterwards, in the background.
// The "sos" rate-limit policy — see ServiceCollectionExtensions.AddWardlineRateLimiting
// for its tuning — replaces the general per-token default here specifically
// so it can be generous enough that a real crisis never trips it.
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

        // The row is the auditable fact of the trigger. Written and
        // committed before anything below runs, so it exists regardless of
        // what the notification path or badge evaluation do next.
        await database.SaveChangesAsync(cancellationToken);

        if (hasTrustedContact)
        {
            // Not awaited: see the class comment. A dropped enqueue (a full
            // queue) is logged inside SosNotificationQueue and leaves the row
            // at Pending — this request has still done its job.
            notifications.Enqueue(sosEvent.Id);
        }

        // Best-effort, for the "reached_out" badge. A failure here must never
        // turn a logged, possibly-notified SOS trigger into a 500 — the thing
        // this request exists to guarantee has already happened above.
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
