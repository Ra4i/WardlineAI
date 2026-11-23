using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Safety;

[ApiController]
[Route("trusted-contacts")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public partial class TrustedContactsController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    IEncryptionService encryption,
    GamificationService gamification,
    TimeProvider clock,
    ILogger<TrustedContactsController> logger) : ControllerBase
{
    private const int MaxNameLength = 255;
    private const int MaxRelationshipLength = 100;

    private const int MaxEmailLength = 254;

    [HttpPost]
    [ProducesResponseType<TrustedContactResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTrustedContactRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var name = RequireName(request.Name);
        var phoneNumber = RequirePhoneNumber(request.PhoneNumber);
        var email = RequireValidEmailOrNull(request.Email);
        var relationship = NormaliseRelationship(request.Relationship);

        var contact = new TrustedContact
        {
            UserId = userId,
            EncryptedName = encryption.Encrypt(name),
            EncryptedPhoneNumber = encryption.Encrypt(phoneNumber),
            EncryptedEmail = email is null ? null : encryption.Encrypt(email),
            Relationship = relationship,
            Priority = request.Priority ?? 0,
        };

        database.TrustedContacts.Add(contact);
        await database.SaveChangesAsync(cancellationToken);

        try
        {
            await gamification.EvaluateBadgesAsync(userId, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Badge evaluation failed after adding a trusted contact for user {UserId}.", userId);
        }

        return CreatedAtAction(nameof(GetById), new { id = contact.Id }, Describe(contact));
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TrustedContactResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var contacts = await database.TrustedContacts
            .Where(contact => contact.UserId == userId)
            .OrderBy(contact => contact.Priority)
            .ThenBy(contact => contact.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(contacts.Select(Describe).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TrustedContactResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(Describe(await LoadAsync(id, cancellationToken)));

    [HttpPatch("{id:guid}")]
    [ProducesResponseType<TrustedContactResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateTrustedContactRequest request, CancellationToken cancellationToken)
    {
        var contact = await LoadAsync(id, cancellationToken);

        if (request.Name is not null)
        {
            contact.EncryptedName = encryption.Encrypt(RequireName(request.Name));
        }

        if (request.PhoneNumber is not null)
        {
            contact.EncryptedPhoneNumber = encryption.Encrypt(RequirePhoneNumber(request.PhoneNumber));
        }

        if (request.Email is not null)
        {
            contact.EncryptedEmail = request.Email.Trim().Length == 0
                ? null
                : encryption.Encrypt(RequireValidEmailOrNull(request.Email)!);
        }

        if (request.Relationship is not null)
        {
            contact.Relationship = NormaliseRelationship(request.Relationship);
        }

        if (request.Priority is { } priority)
        {
            contact.Priority = priority;
        }

        contact.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(contact));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var contact = await LoadAsync(id, cancellationToken);
        var userId = contact.UserId;

        // Safe Mode with nobody to tell is a promise nobody can keep. If this was
        // the last designated contact, turn Safe Mode off and delete the stored
        // location, in the same save as the delete, and leave a notice for the
        // app to show.
        var safeMode = await database.SafeModeStatuses
            .Include(status => status.DesignatedContacts)
            .FirstOrDefaultAsync(status => status.UserId == userId, cancellationToken);

        if (safeMode is { IsActive: true }
            && safeMode.DesignatedContacts.Any(designated => designated.TrustedContactId == id)
            && safeMode.DesignatedContacts.All(designated => designated.TrustedContactId == id))
        {
            safeMode.Deactivate(clock.GetUtcNow());
            safeMode.PendingNotice = SafeModeNotices.ContactsRemoved;

            var location = await database.SafeModeLocations
                .FirstOrDefaultAsync(l => l.UserId == userId, cancellationToken);

            if (location is not null)
            {
                database.SafeModeLocations.Remove(location);
            }

            logger.LogInformation("Safe Mode turned off: the last designated contact was deleted.");
        }

        database.TrustedContacts.Remove(contact);
        await database.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private async Task<TrustedContact> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        return await database.TrustedContacts
            .FirstOrDefaultAsync(contact => contact.Id == id && contact.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("That trusted contact was not found.");
    }

    private static string RequireName(string? name)
    {
        var trimmed = name?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ValidationException("name is required.");
        }

        return trimmed.Length <= MaxNameLength
            ? trimmed
            : throw new ValidationException($"name must be {MaxNameLength} characters or fewer.");
    }

    private static string RequirePhoneNumber(string? phoneNumber)
    {
        var trimmed = phoneNumber?.Trim();

        if (string.IsNullOrEmpty(trimmed)
            || !PhonePattern().IsMatch(trimmed)
            || trimmed.Count(char.IsDigit) < 5)
        {
            throw new ValidationException("phoneNumber must be a valid phone number.");
        }

        return trimmed;
    }

    private static string? RequireValidEmailOrNull(string? email)
    {
        var trimmed = email?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxEmailLength)
        {
            throw new ValidationException($"email must be {MaxEmailLength} characters or fewer.");
        }

        return EmailPattern().IsMatch(trimmed)
            ? trimmed
            : throw new ValidationException("email must be a valid email address.");
    }

    private static string? NormaliseRelationship(string? relationship)
    {
        var trimmed = relationship?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxRelationshipLength
            ? trimmed
            : throw new ValidationException($"relationship must be {MaxRelationshipLength} characters or fewer.");
    }

    private TrustedContactResponse Describe(TrustedContact contact) =>
        new(
            contact.Id.ToString(),
            encryption.Decrypt(contact.EncryptedName),
            encryption.Decrypt(contact.EncryptedPhoneNumber),
            contact.EncryptedEmail is null ? null : encryption.Decrypt(contact.EncryptedEmail),
            contact.Relationship,
            contact.Priority,
            contact.CreatedAt,
            contact.UpdatedAt);

    [GeneratedRegex(@"^\+?[0-9()\-.\s]{5,30}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
