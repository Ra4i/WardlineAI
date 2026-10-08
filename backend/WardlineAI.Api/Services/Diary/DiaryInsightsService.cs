using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Services.Diary;

public sealed class DiaryInsightsService(
    WardlineDbContext database,
    IOptions<DiaryInsightsOptions> options,
    IEncryptionService encryption,
    TimeProvider clock,
    ILogger<DiaryInsightsService> logger)
{
    private readonly DiaryInsightsOptions _options = options.Value;

    public async Task<bool> RefreshAsync(
        Guid userId,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var from = Today(now).AddDays(-_options.WindowDays);

        var existing = await database.DiaryInsights
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

        var entryCount = await database.JournalEntries
            .CountAsync(entry => entry.UserId == userId && entry.EntryDate >= from, cancellationToken);

        if (entryCount == 0)
        {
            return false;
        }

        if (!force && existing is not null && !IsDue(existing, entryCount, now))
        {
            return false;
        }

        var entries = await WindowForAsync(userId, from, cancellationToken);

        var analysis = DiaryInsightsAnalyzer.Analyze(entries);

        Store(existing, userId, analysis, now);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogDebug(
                exception,
                "A concurrent refresh already stored insights for user {UserId}.",
                userId);

            return false;
        }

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
                logger.LogError(
                    exception,
                    "Could not refresh diary insights for user {UserId}. Continuing with the rest.",
                    userId);
            }
        }

        return refreshed;
    }

    public Task<DiaryInsights?> CurrentAsync(Guid userId, CancellationToken cancellationToken = default) =>
        database.DiaryInsights
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

    private bool IsDue(DiaryInsights existing, int entryCount, DateTimeOffset now) =>
        entryCount - existing.EntryCount >= _options.EntriesPerRefresh
        || existing.IsStaleAt(now, TimeSpan.FromHours(_options.MinimumHoursBetweenRuns));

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

                .OrderBy(row => row.GeneratedAt.HasValue)
                .ThenBy(row => row.GeneratedAt)
                .ThenBy(row => row.UserId)
                .Take(_options.MaxUsersPerRun)
                .Select(row => row.UserId),
        ];
    }

    private async Task<List<AnalyzeDiaryEntry>> WindowForAsync(
        Guid userId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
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
                entry.EncryptedTriggers,
                entry.EncryptedWhatHelped,
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(row => new AnalyzeDiaryEntry(
                row.EntryDate,
                row.Mood,
                row.Craving,
                row.UsedToday,
                DiaryTagsEncryption.Decrypt(encryption, row.EncryptedTriggers).Tags,
                DiaryTagsEncryption.Decrypt(encryption, row.EncryptedWhatHelped).Tags)),
        ];
    }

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

        existing.Insights = DiaryInsightSet.From(
            analysis.Insights.Select(insight =>
                new DiaryInsight(insight.Kind, insight.Statement, insight.Strategy)));

        existing.GeneratedAt = now;
        existing.UpdatedAt = now;
    }

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
