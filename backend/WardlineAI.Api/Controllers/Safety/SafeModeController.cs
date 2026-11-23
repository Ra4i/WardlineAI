using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Safety;

[ApiController]
[Route("safe-mode")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class SafeModeController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    IEncryptionService encryption,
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

        // Activating starts a fresh inactivity window; clearing the last alert
        // lets the inactivity job alert again.
        status.LastActivityAt = now;
        status.LastAlertSentAt = null;
        status.PendingNotice = null;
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
            return Ok(Describe(status, _options.DefaultInactivityThresholdMinutes));
        }

        status.Deactivate(clock.GetUtcNow());
        status.PendingNotice = null;

        // Turning Safe Mode off also deletes the stored location.
        var location = await database.SafeModeLocations
            .FirstOrDefaultAsync(l => l.UserId == userId, cancellationToken);

        if (location is not null)
        {
            database.SafeModeLocations.Remove(location);
        }

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(status));
    }

    // The app has shown the "contacts removed" notice; stop sending it.
    [HttpPost("notice/dismiss")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DismissNotice(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        await database.SafeModeStatuses
            .Where(status => status.UserId == userId && status.PendingNotice != null)
            .ExecuteUpdateAsync(
                update => update.SetProperty(status => status.PendingNotice, (string?)null),
                cancellationToken);

        return NoContent();
    }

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

        location.EncryptedLatitude = encryption.Encrypt(latitude.ToString("R", CultureInfo.InvariantCulture));
        location.EncryptedLongitude = encryption.Encrypt(longitude.ToString("R", CultureInfo.InvariantCulture));
        location.RecordedAt = now;

        // A location ping counts as proof of life.
        status.LastActivityAt = now;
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
            throw new SafeModeNeedsContactException();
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
        // Ownership is checked here so a user cannot designate someone else's contact.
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

    private SafeModeStatusResponse Describe(SafeModeStatus status) => Describe(status, 0);

    // A threshold stored under an older, lower minimum is shown as what the
    // inactivity check really uses (see SafeModeOptions.EffectiveThreshold).
    private SafeModeStatusResponse Describe(SafeModeStatus? status, int defaultThresholdMinutes) =>
        status is null
            ? new SafeModeStatusResponse(
                false, null, _options.EffectiveThreshold(defaultThresholdMinutes), _options.MinInactivityThresholdMinutes, null, [])
            : new SafeModeStatusResponse(
                status.IsActive,
                status.ActivatedAt,
                _options.EffectiveThreshold(status.InactivityThresholdMinutes),
                _options.MinInactivityThresholdMinutes,
                status.LastActivityAt,
                [.. status.DesignatedContacts.Select(contact => contact.TrustedContactId.ToString())],
                status.PendingNotice);
}
