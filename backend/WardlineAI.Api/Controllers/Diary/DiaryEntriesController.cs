using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Controllers.Diary;

[ApiController]
[Route("diary-entries")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class DiaryEntriesController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    DiaryInsightsQueue insights,
    IEncryptionService encryption,
    GamificationService gamification,
    ChallengeCompletionService challengeCompletion,
    TimeProvider clock,
    ILogger<DiaryEntriesController> logger) : ControllerBase
{
    private const int PageSize = 31;

    private const int MaxNoteLength = 10_000;

    [HttpPost]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreateDiaryEntryRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var today = Today();

        var mood = RequirePlausibleMood(request.Mood);
        var craving = RequirePlausibleCraving(request.Craving);

        var usedToday = request.UsedToday
            ?? throw new ValidationException("usedToday is required.");

        var triggers = RequireUsableTags(request.Triggers, nameof(request.Triggers));
        var whatHelped = RequireUsableTags(request.WhatHelped, nameof(request.WhatHelped));
        var note = NormaliseNote(request.Note);
        var clientEntryId = NormaliseClientEntryId(request.ClientEntryId);

        if (clientEntryId is not null)
        {
            var existing = await database.JournalEntries
                .FirstOrDefaultAsync(
                    entry => entry.UserId == userId && entry.ClientEntryId == clientEntryId,
                    cancellationToken);

            if (existing is not null)
            {
                return Ok(Describe(existing, today));
            }
        }

        var created = new JournalEntry
        {
            UserId = userId,
            EntryDate = today,
            Mood = mood,
            Craving = craving,
            UsedToday = usedToday,
            EncryptedTriggers = DiaryTagsEncryption.Encrypt(encryption, triggers),
            EncryptedWhatHelped = DiaryTagsEncryption.Encrypt(encryption, whatHelped),
            EncryptedNote = note is null ? null : encryption.Encrypt(note),
            ClientEntryId = clientEntryId,
        };

        database.JournalEntries.Add(created);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (clientEntryId is not null)
        {
            database.Entry(created).State = EntityState.Detached;

            var stored = await database.JournalEntries
                .FirstOrDefaultAsync(
                    entry => entry.UserId == userId && entry.ClientEntryId == clientEntryId,
                    cancellationToken);

            if (stored is null)
            {
                throw;
            }

            return Ok(Describe(stored, today));
        }

        insights.Enqueue(userId);

        try
        {
            await gamification.AwardPointsAsync(userId, GamificationPointValues.DiaryEntrySaved, cancellationToken);
            await gamification.EvaluateBadgesAsync(userId, cancellationToken);
            await challengeCompletion.NotifyEventAsync(
                userId, ChallengeEventType.DiaryEntryLogged, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Gamification update failed after a diary entry for user {UserId}.", userId);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            Describe(created, today));
    }

    [HttpGet]
    [ProducesResponseType<DiaryEntryPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] string? cursor,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var today = Today();

        var query = database.JournalEntries.Where(entry => entry.UserId == userId);

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            if (!Guid.TryParse(cursor, out var cursorId))
            {
                throw new ValidationException("That cursor is not a valid entry id.");
            }

            var after = await database.JournalEntries
                .Where(entry => entry.Id == cursorId && entry.UserId == userId)
                .Select(entry => new { entry.CreatedAt })
                .FirstOrDefaultAsync(cancellationToken)

                ?? throw new ValidationException("That cursor does not point at one of your entries.");

            query = query.Where(entry => entry.CreatedAt < after.CreatedAt);
        }

        var found = await query
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .Take(PageSize + 1)
            .ToListAsync(cancellationToken);

        var page = found.Take(PageSize).ToList();

        return Ok(new DiaryEntryPageResponse(
            [.. page.Select(entry => Describe(entry, today))],
            found.Count > PageSize ? page[^1].Id.ToString() : null));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(Describe(await LoadAsync(id, cancellationToken), Today()));

    [HttpPatch("{id:guid}")]
    [ProducesResponseType<DiaryEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateDiaryEntryRequest request,
        CancellationToken cancellationToken)
    {
        var today = Today();
        var entry = await LoadAsync(id, cancellationToken);

        if (!entry.IsEditableOn(today))
        {
            throw new ValidationException(
                $"That entry is for {entry.EntryDate:yyyy-MM-dd} and can no longer be changed. "
                + "Diary entries can only be edited on the day they are for.");
        }

        if (request.Mood is { } mood)
        {
            entry.Mood = RequirePlausibleMood(mood);
        }

        if (request.Craving is { } craving)
        {
            entry.Craving = RequirePlausibleCraving(craving);
        }

        if (request.UsedToday is { } usedToday)
        {
            entry.UsedToday = usedToday;
        }

        if (request.Triggers is not null)
        {
            entry.EncryptedTriggers = DiaryTagsEncryption.Encrypt(
                encryption, RequireUsableTags(request.Triggers, nameof(request.Triggers)));
        }

        if (request.WhatHelped is not null)
        {
            entry.EncryptedWhatHelped = DiaryTagsEncryption.Encrypt(
                encryption, RequireUsableTags(request.WhatHelped, nameof(request.WhatHelped)));
        }

        if (request.Note is not null)
        {
            var note = NormaliseNote(request.Note);

            entry.EncryptedNote = note is null ? null : encryption.Encrypt(note);
        }

        entry.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(entry, today));
    }

    private async Task<JournalEntry> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        return await database.JournalEntries
            .FirstOrDefaultAsync(entry => entry.Id == id && entry.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("That diary entry was not found.");
    }

    private static int RequirePlausibleMood(int? mood)
    {
        var value = mood ?? throw new ValidationException("mood is required.");

        return DiaryScales.IsPlausibleMood(value)
            ? value
            : throw new ValidationException(
                $"mood must be between {DiaryScales.MoodMin} and {DiaryScales.MoodMax}.");
    }

    private static int RequirePlausibleCraving(int? craving)
    {
        var value = craving ?? throw new ValidationException("craving is required.");

        return DiaryScales.IsPlausibleCraving(value)
            ? value
            : throw new ValidationException(
                $"craving must be between {DiaryScales.CravingMin} and {DiaryScales.CravingMax}.");
    }

    private static DiaryTags RequireUsableTags(List<string?>? tags, string field)
    {
        var cleaned = DiaryTags.From(tags);

        return cleaned.HasOverlongTag()
            ? throw new ValidationException(
                $"Each {field} tag must be {DiaryTags.MaxTagLength} characters or fewer.")
            : cleaned;
    }

    private static string? NormaliseNote(string? note)
    {
        var trimmed = note?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxNoteLength
            ? trimmed
            : throw new ValidationException($"note must be {MaxNoteLength} characters or fewer.");
    }

    private static string? NormaliseClientEntryId(string? clientEntryId)
    {
        var trimmed = clientEntryId?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= 64
            ? trimmed
            : throw new ValidationException("clientEntryId must be 64 characters or fewer.");
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private DiaryEntryResponse Describe(JournalEntry entry, DateOnly today) =>
        new(
            entry.Id.ToString(),
            entry.EntryDate,
            entry.Mood,
            entry.Craving,
            entry.UsedToday,
            DiaryTagsEncryption.Decrypt(encryption, entry.EncryptedTriggers).Tags,
            DiaryTagsEncryption.Decrypt(encryption, entry.EncryptedWhatHelped).Tags,
            entry.EncryptedNote is null ? null : encryption.Decrypt(entry.EncryptedNote),
            entry.IsEditableOn(today),
            entry.CreatedAt,
            entry.UpdatedAt);
}
