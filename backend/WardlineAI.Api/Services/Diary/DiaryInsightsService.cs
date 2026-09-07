using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Diary;

// Gathers a person's recent diary, asks the AI service what is in it, and
// stores the answer.
//
// The split, once more: this reads the rows, sends them, and writes back what
// came home. It does not decide what counts as a pattern, how strong one has to
// be, or how many entries are enough — all of that is the pure function in the
// AI service's app/insights.py, which is why that behaviour is tested over there
// against synthetic histories rather than through a database here.
//
// Called from three places, all through RefreshAsync: the worker draining the
// queue after a diary save, the nightly sweep, and the on-demand path when
// someone opens the screen and their reading is stale. They differ only in what
// they pass for `force`.
public sealed class DiaryInsightsService(
    WardlineDbContext database,
    AiServiceClient aiService,
    IOptions<DiaryInsightsOptions> options,
    TimeProvider clock,
    ILogger<DiaryInsightsService> logger)
{
    private readonly DiaryInsightsOptions _options = options.Value;

    // Recomputes one person's insights, if they are due. True if a new reading
    // was actually stored.
    //
    // Every reason not to recompute is an ordinary state rather than a failure:
    // the reading is an hour old, nothing new has been written since, they have
    // no diary at all, the AI service is unavailable. All of them leave whatever
    // is stored in place, which is what the screen keeps showing.
    public async Task<bool> RefreshAsync(
        Guid userId,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var from = Today(now).AddDays(-_options.WindowDays);

        var existing = await database.DiaryInsights
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

        // Counted before the entries are loaded, so the common case — a person
        // whose reading is current — costs one cheap count rather than pulling
        // a month of diary out of the database to decide against using it.
        var entryCount = await database.JournalEntries
            .CountAsync(entry => entry.UserId == userId && entry.EntryDate >= from, cancellationToken);

        if (entryCount == 0)
        {
            // Nothing to look at. Not stored as a not-enough-data row either:
            // GET answers that from the absence of a row, and writing one would
            // mean every account that never opens the diary gets a row saying
            // so.
            return false;
        }

        if (!force && existing is not null && !IsDue(existing, entryCount, now))
        {
            return false;
        }

        var entries = await WindowForAsync(userId, from, cancellationToken);

        var analysis = await aiService.AnalyzeDiaryAsync(entries, cancellationToken);

        if (analysis is null)
        {
            // AiServiceClient has already logged why. Nothing is stored, so
            // GeneratedAt is not moved forward: the next sweep treats this
            // person as still owed a reading rather than as one who has had
            // their turn.
            return false;
        }

        Store(existing, userId, analysis, now);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            // Two refreshes for one person raced to write their first reading —
            // the nightly sweep and the queue worker can overlap — and the
            // unique index refused the second. The winner's reading was taken
            // over the same diary seconds earlier, so there is nothing to
            // reconcile and nothing worth retrying.
            logger.LogDebug(
                exception,
                "A concurrent refresh already stored insights for user {UserId}.",
                userId);

            return false;
        }

        // The one line that explains a sentence appearing on someone's screen.
        // Kinds and counts only — never the statements themselves, which are
        // about a person's diary and have no business in a log file. Request
        // logging makes the same promise about diary bodies; this keeps it.
        logger.LogInformation(
            "Analysed {EntryCount} diary entries for user {UserId}: {Status}, "
            + "{InsightCount} insights ({Kinds}).",
            analysis.EntryCount,
            userId,
            analysis.Status,
            analysis.Insights.Count,
            string.Join(", ", analysis.Insights.Select(insight => insight.Kind)));

        return true;
    }

    // The nightly sweep. Returns how many readings were actually retaken.
    //
    // People are taken one at a time rather than in one transaction: whoever
    // fails should not cost everyone else their reading, and one stored analysis
    // is complete on its own.
    public async Task<int> RefreshDueAsync(CancellationToken cancellationToken = default)
    {
        var due = await DueUserIdsAsync(cancellationToken);

        logger.LogInformation("Refreshing diary insights for {UserCount} people.", due.Count);

        var refreshed = 0;

        foreach (var userId in due)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (await RefreshAsync(userId, force: false, cancellationToken))
                {
                    refreshed++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One person's problem is not the rest of the night's.
                logger.LogError(
                    exception,
                    "Could not refresh diary insights for user {UserId}. Continuing with the rest.",
                    userId);
            }
        }

        return refreshed;
    }

    // The current reading, or null if none has ever been taken.
    public Task<DiaryInsights?> CurrentAsync(Guid userId, CancellationToken cancellationToken = default) =>
        database.DiaryInsights
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

    // Whether a stored reading is old enough, or out of date enough, to retake.
    //
    // Two independent reasons, because they answer different questions. The
    // entry count is "has anything happened since?" — the after-every-N-entries
    // trigger the spec asks for. The interval is "is this reading still about
    // now?" — a window that has moved on under a person who has stopped writing.
    private bool IsDue(DiaryInsights existing, int entryCount, DateTimeOffset now) =>
        entryCount - existing.EntryCount >= _options.EntriesPerRefresh
        || existing.IsStaleAt(now, TimeSpan.FromHours(_options.MinimumHoursBetweenRuns));

    // The people a sweep should look at: anyone with diary in the window whose
    // reading is missing or stale.
    //
    // Two queries and an ordering in memory, rather than one query that joins
    // the two tables. The candidate set is people who wrote something in the
    // last few weeks, which is a small fraction of the users table and smaller
    // still than the diary itself — and the alternative is a correlated subquery
    // whose translation is a thing to hope for rather than read. Cheap enough,
    // and obvious, which matters more for something that runs unattended at 4am.
    private async Task<List<Guid>> DueUserIdsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var since = now.AddHours(-_options.MinimumHoursBetweenRuns);
        var from = Today(now).AddDays(-_options.WindowDays);

        var candidates = await database.JournalEntries
            .Where(entry => entry.EntryDate >= from)
            .Select(entry => entry.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return [];
        }

        var taken = await database.DiaryInsights
            .Where(row => candidates.Contains(row.UserId))
            .Select(row => new { row.UserId, row.GeneratedAt })
            .ToDictionaryAsync(row => row.UserId, row => row.GeneratedAt, cancellationToken);

        return
        [
            .. candidates
                .Select(userId => new
                {
                    UserId = userId,
                    GeneratedAt = taken.TryGetValue(userId, out var at) ? at : (DateTimeOffset?)null,
                })
                .Where(row => row.GeneratedAt is null || row.GeneratedAt < since)

                // Longest-unread first, so a sweep that hits MaxUsersPerRun
                // starves nobody: whoever is cut off tonight is at the front
                // tomorrow. The same arrangement TaskAdaptationService uses, for
                // the same reason. The id breaks ties so a run is repeatable.
                .OrderBy(row => row.GeneratedAt.HasValue)
                .ThenBy(row => row.GeneratedAt)
                .ThenBy(row => row.UserId)
                .Take(_options.MaxUsersPerRun)
                .Select(row => row.UserId),
        ];
    }

    // The trailing window that goes over the wire.
    //
    // Newest first and then capped, so a person who writes several entries a day
    // through a bad fortnight sends that fortnight rather than the oldest days
    // of the month. The AI service sorts by date itself, so the order this
    // returns in does not affect the answer — only which entries are in it.
    //
    // The note is not selected. It is the diary's free-text half, nothing
    // analyses it, and the surest way to keep that promise is for it never to
    // leave the database — see AnalyzeDiaryEntry.
    private async Task<List<AnalyzeDiaryEntry>> WindowForAsync(
        Guid userId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        // The tag lists are projected as DiaryTags rather than as their inner
        // Tags, and unwrapped below. They are value-converted jsonb columns, so
        // reaching through one inside the query would ask the provider to
        // translate a member access on the C# side of a converter — the
        // conversion happens on materialisation, which has not happened yet.
        var rows = await database.JournalEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId && entry.EntryDate >= from)
            .OrderByDescending(entry => entry.EntryDate)
            .ThenByDescending(entry => entry.CreatedAt)
            .Take(_options.MaxEntries)
            .Select(entry => new
            {
                entry.EntryDate,
                entry.Mood,
                entry.Craving,
                entry.UsedToday,
                entry.Triggers,
                entry.WhatHelped,
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(row => new AnalyzeDiaryEntry(
                row.EntryDate,
                row.Mood,
                row.Craving,
                row.UsedToday,
                row.Triggers.Tags,
                row.WhatHelped.Tags)),
        ];
    }

    // Replaces the stored reading, or writes the first one.
    //
    // Replaced rather than appended: insights are a current reading, not a
    // history. Keeping the old ones would leave the screen able to show a
    // pattern that has since passed, and GeneratedAt exists precisely so a
    // superseded reading is recognisable as superseded.
    private void Store(
        DiaryInsights? existing,
        Guid userId,
        DiaryAnalysis analysis,
        DateTimeOffset now)
    {
        if (existing is null)
        {
            existing = new DiaryInsights { UserId = userId };

            database.DiaryInsights.Add(existing);
        }

        existing.Status = analysis.Status;
        existing.EntryCount = analysis.EntryCount;
        existing.MinimumEntries = analysis.MinimumEntries;

        // Anything blank or missing a strategy is dropped on the way in, so a
        // malformed statement cannot reach a screen — see DiaryInsightSet.From.
        existing.Insights = DiaryInsightSet.From(
            analysis.Insights.Select(insight =>
                new DiaryInsight(insight.Kind, insight.Statement, insight.Strategy)));

        existing.GeneratedAt = now;
        existing.UpdatedAt = now;
    }

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
