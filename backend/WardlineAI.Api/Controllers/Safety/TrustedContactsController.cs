using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Encryption;
using WardlineAI.Api.Services.Gamification;

namespace WardlineAI.Api.Controllers.Safety;

// Who to notify on SOS, and who Safe Mode may share a location with — see
// TASK-023, which reads these rows but is built on top of this controller,
// never the other way round.
//
// Name, phone number and email are the one kind of content this API stores
// that identifies someone by name, so they go through IEncryptionService on
// every write and never sit in a log, a response cache or a database column
// as plaintext. Everything else about a contact — relationship, priority — is
// ordinary metadata and stored as-is.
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

    // RFC 5321's own limit on a full email address, and the ceiling every
    // other free-text field here already has — TASK-032: a format check
    // alone does not stop an unbounded string, since the regex has no upper
    // bound on repetition.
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

        // TASK-026, best-effort: for "Trusted Circle" — a failure here must
        // never turn a saved contact into a failed request.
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
            // An explicit empty string clears the email; anything else must
            // still look like one.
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

        // Any Safe Mode designation naming this contact is removed by the
        // database's own cascade (fk_safe_mode_contacts_trusted_contacts_...),
        // not by anything read here — see SafeModeContact's mapping in
        // WardlineDbContext. Deleting a contact must never leave a dangling
        // reference for Safe Mode or SOS to trip over.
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

    // Deliberately permissive: digits, spaces and the punctuation a phone
    // number is actually written with, in any country. What it refuses is
    // letters and anything that is clearly not a phone number at all — the
    // rule asks for "malformed" to be caught, not for a specific country's
    // dialling format to be enforced.
    private static string RequirePhoneNumber(string? phoneNumber)
    {
        var trimmed = phoneNumber?.Trim();

        // The shape check allows punctuation but not letters; the digit count
        // is what actually distinguishes a phone number from a string of bare
        // punctuation, which the shape check alone would accept.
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
