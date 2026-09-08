using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Gamification;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Gamification;

namespace WardlineAI.Api.Controllers.Diary;

// The recovery diary: how the day felt, how strong the urge was, whether they
// used, what set it off, and what helped.
//
// Two rules shape everything here, and both are about the diary being a record
// rather than a draft of one:
//
//   Writing is safe to retry. A phone with bad signal will send the same entry
//   twice, and clientEntryId makes the second request return the first one's
//   row instead of storing the evening again.
//
//   The past is not editable. PATCH works on today's entry only. What someone
//   wrote yesterday is what happened yesterday, and TASK-015's patterns are
//   worth nothing if the history behind them can be tidied up afterwards.
//
// Nothing here interprets an entry. Deciding what a run of high cravings means
// belongs to the AI service, reading rows this controller stored — and it
// happens after the fact, never during a save. A stored entry asks for the
// analysis to be redone by dropping a user id in a queue, which is a bounded,
// non-blocking write; the answer arrives on the diary screen a moment later
// through GET /diary-insights. Writing must never wait on being understood.
[ApiController]
[Route("diary-entries")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class DiaryEntriesController(
    WardlineDbContext database,
    ICurrentUser currentUser,
    DiaryInsightsQueue insights,
    GamificationService gamification,
    ChallengeCompletionService challengeCompletion,
    TimeProvider clock,
    ILogger<DiaryEntriesController> logger) : ControllerBase
{
    // How many entries one page holds. A month of daily entries, so the common
    // case — opening the diary and scrolling back a little — is one request.
    private const int PageSize = 31;

    // TASK-032: every other free-text field on this entry has a length
    // ceiling (tags, the client entry id); Note was the one that did not.
    // A page of writing is a few thousand characters at most — this is
    // generous well beyond that while still refusing an unbounded body.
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

        // No default. "Did you use today" is the question this whole feature is
        // built around, and an entry that answers it by omission answers it
        // with whatever the server assumed.
        var usedToday = request.UsedToday
            ?? throw new ValidationException("usedToday is required.");

        var triggers = RequireUsableTags(request.Triggers, nameof(request.Triggers));
        var whatHelped = RequireUsableTags(request.WhatHelped, nameof(request.WhatHelped));
        var note = NormaliseNote(request.Note);
        var clientEntryId = NormaliseClientEntryId(request.ClientEntryId);

        // The retry check. Done before the insert rather than by catching the
        // unique violation, so the ordinary duplicate — a client resending
        // because it never saw the response — costs a read rather than a failed
        // transaction.
        if (clientEntryId is not null)
        {
            var existing = await database.JournalEntries
                .FirstOrDefaultAsync(
                    entry => entry.UserId == userId && entry.ClientEntryId == clientEntryId,
                    cancellationToken);

            if (existing is not null)
            {
                // 200, not 201: nothing was created by this request. The client
                // treats both as success and clears its draft either way.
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
            Triggers = triggers,
            WhatHelped = whatHelped,
            Note = note,
            ClientEntryId = clientEntryId,
        };

        database.JournalEntries.Add(created);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (clientEntryId is not null)
        {
            // Two retries of the same entry arriving at once: the check above
            // found nothing for either, and the index refused the second. The
            // row the winner wrote is the right answer for both.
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

        // A new entry may change what the last few weeks say, so the analysis is
        // asked for again. Only here, and not on the retry path above: that
        // request stored nothing, so there is nothing new to read.
        //
        // Not awaited, and its result deliberately ignored. This is the whole of
        // "analysis never blocks a save" — the queue drops the request when it is
        // full and the nightly sweep picks the person up instead, which costs
        // them a few hours of staleness and costs this request nothing.
        insights.Enqueue(userId);

        // TASK-026/TASK-027, best-effort: a points/badges/challenge failure
        // must never turn a diary entry the user just wrote into a failed
        // save.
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

    // The diary, newest first.
    //
    // Paged by cursor rather than by page number: the diary grows at the newest
    // end, so an entry written between two requests would shift every later
    // page down by one and the reader would meet the same entry twice.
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

                // A cursor for an entry that is not the caller's, or no longer
                // exists, is refused rather than silently restarting the list —
                // a reader who paged past the end should not loop back to the
                // top without noticing.
                ?? throw new ValidationException("That cursor does not point at one of your entries.");

            // Strictly older than the last entry of the previous page.
            //
            // CreatedAt alone, and not a composite key including the id,
            // because Postgres has no C#-expressible ordering on uuid to break
            // a tie with. It cannot bite here: created_at defaults to now(),
            // which is the transaction's start time, and two entries are never
            // written in one transaction.
            query = query.Where(entry => entry.CreatedAt < after.CreatedAt);
        }

        // One more than a page, so "is there another page" is answered without a
        // second count query.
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

    // Corrects today's entry.
    //
    // Absent means "leave alone", like the preferences PATCH: the client sends
    // what the user changed, and an empty body is a no-op rather than an error.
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

        // 400 rather than 403: nothing about the caller's permissions changed,
        // and the same request would have been accepted this morning. The
        // message says which day the entry is for so the client can say so too,
        // rather than reporting a refusal it cannot explain.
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
            entry.Triggers = RequireUsableTags(request.Triggers, nameof(request.Triggers));
        }

        if (request.WhatHelped is not null)
        {
            entry.WhatHelped = RequireUsableTags(request.WhatHelped, nameof(request.WhatHelped));
        }

        if (request.Note is not null)
        {
            // An empty string clears the note, which is the only way to remove
            // one — null already means "not part of this change".
            entry.Note = NormaliseNote(request.Note);
        }

        entry.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);

        return Ok(Describe(entry, today));
    }

    // The caller's own entry, or a 404.
    //
    // Scoped to the user, and 404 rather than 403 for anyone else's: whether an
    // entry id exists is not something to confirm to someone who cannot read
    // it. A diary is the most private thing this app stores.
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

    // Cleans the list, then refuses it if anything in it was too long to be a
    // tag. Cleaning silently is right for a stray space or a repeat; truncating
    // someone's words is not, so that case is reported instead.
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

    private static DiaryEntryResponse Describe(JournalEntry entry, DateOnly today) =>
        new(
            entry.Id.ToString(),
            entry.EntryDate,
            entry.Mood,
            entry.Craving,
            entry.UsedToday,
            entry.Triggers.Tags,
            entry.WhatHelped.Tags,
            entry.Note,
            entry.IsEditableOn(today),
            entry.CreatedAt,
            entry.UpdatedAt);
}
