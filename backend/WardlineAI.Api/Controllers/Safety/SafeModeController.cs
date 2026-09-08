using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Safety;

// Opt-in location sharing, fully in the user's control: they choose when it is
// on, who is designated to see it, and how long they may go quiet before an
// alert fires. Nothing here sends anything anywhere — see
// Services.Notifications.IAlertService, which SafeModeInactivityService calls
// once a breach is found — and nothing here decides what Safe Mode being on
// means for the SOS button; that is TASK-024.
[ApiController]
[Route("safe-mode")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class SafeModeController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    IOptions<SafeModeOptions> options,
    TimeProvider clock) : ControllerBase
{
    private readonly SafeModeOptions _options = options.Value;

    [HttpGet]
    [ProducesResponseType<SafeModeStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var status = await LoadWithContactsAsync(userId, cancellationToken);

        return Ok(Describe(status, _options.DefaultInactivityThresholdMinutes));
    }

    // Turning Safe Mode on. Requires at least one trusted contact: a session
    // nobody is designated to watch is a location logger, not the feature
    // TASK-023 describes.
    [HttpPost("activate")]
    [ProducesResponseType<SafeModeStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Activate(
        [FromBody] ActivateSafeModeRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var contactIds = RequireContactIds(request.TrustedContactIds);
        var threshold = ClampThreshold(request.InactivityThresholdMinutes ?? _options.DefaultInactivityThresholdMinutes);

        await RequireOwnedContactsAsync(userId, contactIds, cancellationToken);

        var status = await LoadWithContactsAsync(userId, cancellationToken);

        if (status is null)
        {
            status = new SafeModeStatus { UserId = userId };
            database.SafeModeStatuses.Add(status);
        }

        var now = clock.GetUtcNow();
        status.IsActive = true;
        status.ActivatedAt = now;
        status.InactivityThresholdMinutes = threshold;

        // Activity starts counting from the moment it turns on, not from
        // whenever the first location update happens to arrive — otherwise a
        // slow first fix would already look like a breach.
        status.LastActivityAt = now;
        status.LastAlertSentAt = null;
        status.UpdatedAt = now;

        ReplaceDesignatedContacts(status, contactIds);

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(status));
    }

    [HttpPost("deactivate")]
    [ProducesResponseType<SafeModeStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Deactivate(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var status = await LoadWithContactsAsync(userId, cancellationToken);

        if (status is not { IsActive: true })
        {
            // Already off, or never turned on: a no-op, not an error — the
            // client cannot easily know which state it is racing against.
            return Ok(Describe(status, _options.DefaultInactivityThresholdMinutes));
        }

        status.IsActive = false;
        status.ActivatedAt = null;
        status.LastActivityAt = null;
        status.LastAlertSentAt = null;
        status.UpdatedAt = clock.GetUtcNow();

        // Retention: OFF means nothing cached, not paused — the location row
        // is removed outright rather than marked stale.
        var location = await database.SafeModeLocations
            .FirstOrDefaultAsync(l => l.UserId == userId, cancellationToken);

        if (location is not null)
        {
            database.SafeModeLocations.Remove(location);
        }

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(status));
    }

    // Changes the threshold or the designated contacts without turning Safe
    // Mode off and back on.
    [HttpPatch("settings")]
    [ProducesResponseType<SafeModeStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateSafeModeSettingsRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var status = await LoadWithContactsAsync(userId, cancellationToken)
            ?? throw new ValidationException("Safe Mode has never been activated.");

        if (request.InactivityThresholdMinutes is { } threshold)
        {
            status.InactivityThresholdMinutes = ClampThreshold(threshold);
        }

        if (request.TrustedContactIds is not null)
        {
            var contactIds = RequireContactIds(request.TrustedContactIds);
            await RequireOwnedContactsAsync(userId, contactIds, cancellationToken);
            ReplaceDesignatedContacts(status, contactIds);
        }

        status.UpdatedAt = clock.GetUtcNow();
        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(status));
    }

    // A location ping while Safe Mode is on. This is the only thing that
    // advances LastActivityAt, so this is also, in effect, the heartbeat the
    // inactivity sweep watches — see SafeModeInactivityService.
    [HttpPost("location")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> PostLocation(
        [FromBody] LocationUpdateRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var latitude = request.Latitude ?? throw new ValidationException("latitude is required.");
        var longitude = request.Longitude ?? throw new ValidationException("longitude is required.");

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new ValidationException("latitude/longitude are out of range.");
        }

        var status = await database.SafeModeStatuses
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        // Refused rather than silently stored: a write that reached the
        // database while Safe Mode is off is exactly the retention rule this
        // feature must never break.
        if (status is not { IsActive: true })
        {
            throw new ValidationException("Safe Mode is not active.");
        }

        var now = clock.GetUtcNow();

        var location = await database.SafeModeLocations
            .FirstOrDefaultAsync(l => l.UserId == userId, cancellationToken);

        if (location is null)
        {
            location = new SafeModeLocation { UserId = userId };
            database.SafeModeLocations.Add(location);
        }

        location.Latitude = latitude;
        location.Longitude = longitude;
        location.RecordedAt = now;

        status.LastActivityAt = now;

        // Activity resumed, so a fresh breach later deserves a fresh alert.
        status.LastAlertSentAt = null;
        status.UpdatedAt = now;

        await database.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private async Task<SafeModeStatus?> LoadWithContactsAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.SafeModeStatuses
            .Include(status => status.DesignatedContacts)
            .FirstOrDefaultAsync(status => status.UserId == userId, cancellationToken);

    private static List<Guid> RequireContactIds(List<string>? rawIds)
    {
        if (rawIds is null || rawIds.Count == 0)
        {
            throw new ValidationException("At least one trustedContactId is required.");
        }

        var parsed = new List<Guid>();

        foreach (var raw in rawIds)
        {
            if (!Guid.TryParse(raw, out var id))
            {
                throw new ValidationException($"'{raw}' is not a valid trusted contact id.");
            }

            parsed.Add(id);
        }

        return [.. parsed.Distinct()];
    }

    private async Task RequireOwnedContactsAsync(
        Guid userId, List<Guid> contactIds, CancellationToken cancellationToken)
    {
        var owned = await database.TrustedContacts
            .Where(contact => contact.UserId == userId && contactIds.Contains(contact.Id))
            .Select(contact => contact.Id)
            .ToListAsync(cancellationToken);

        var missing = contactIds.Except(owned).ToList();

        if (missing.Count > 0)
        {
            throw new ValidationException(
                $"These trusted contacts were not found: {string.Join(", ", missing)}.");
        }
    }

    private void ReplaceDesignatedContacts(SafeModeStatus status, List<Guid> contactIds)
    {
        foreach (var existing in status.DesignatedContacts.ToList())
        {
            if (!contactIds.Contains(existing.TrustedContactId))
            {
                database.SafeModeContacts.Remove(existing);
            }
        }

        var alreadyDesignated = status.DesignatedContacts
            .Select(contact => contact.TrustedContactId)
            .ToHashSet();

        foreach (var contactId in contactIds.Where(id => !alreadyDesignated.Contains(id)))
        {
            status.DesignatedContacts.Add(new SafeModeContact
            {
                TrustedContactId = contactId,
            });
        }
    }

    private int ClampThreshold(int minutes) =>
        Math.Clamp(minutes, _options.MinInactivityThresholdMinutes, _options.MaxInactivityThresholdMinutes);

    private static SafeModeStatusResponse Describe(SafeModeStatus status) => Describe(status, 0);

    private static SafeModeStatusResponse Describe(SafeModeStatus? status, int defaultThresholdMinutes) =>
        status is null
            ? new SafeModeStatusResponse(false, null, defaultThresholdMinutes, null, [])
            : new SafeModeStatusResponse(
                status.IsActive,
                status.ActivatedAt,
                status.InactivityThresholdMinutes,
                status.LastActivityAt,
                [.. status.DesignatedContacts.Select(contact => contact.TrustedContactId.ToString())]);
}
