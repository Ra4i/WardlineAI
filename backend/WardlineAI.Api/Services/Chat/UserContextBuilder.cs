using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Contracts.Progress;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Progress;

namespace WardlineAI.Api.Services.Chat;

// Builds the UserContext a chat turn carries to the model. Every field is read
// from what the app already stored; a field with nothing behind it stays null
// rather than being estimated. Never logs what it reads.
public sealed class UserContextBuilder(
    WardlineDbContext database,
    IEncryptionService encryption,
    TimeProvider clock,
    IOptions<ChatOptions> options,
    ILogger<UserContextBuilder> logger)
{
    private static readonly string[] ScoredRiskLevels = [RiskLevels.Low, RiskLevels.Moderate, RiskLevels.High];

    public async Task<UserContext> BuildAsync(Guid userId, UserMode? mode, CancellationToken cancellationToken)
    {
        var wireMode = mode is { } known ? UserModes.ToWire(known) : null;

        // A parent or a friend is not the person at risk, and their own app
        // data is not what the conversation is about: mode alone.
        if (mode is UserMode.Parent or UserMode.Friend)
        {
            return new UserContext(wireMode);
        }

        var settings = options.Value;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        // One DbContext, so one query at a time.
        return new UserContext(
            wireMode,
            RiskLevel: await RiskLevelAsync(userId, cancellationToken),
            PendingTasksToday: await PendingTasksAsync(userId, today, settings.MaxPendingTasks, cancellationToken),
            DiaryWeek: await DiaryWeekAsync(userId, today, settings, cancellationToken),
            Insights: await InsightsAsync(userId, settings.MaxInsights, cancellationToken),
            EmotionTrend: await EmotionTrendAsync(userId, settings.EmotionTrendMessages, cancellationToken),
            StreakDays: await StreakDaysAsync(userId, today, cancellationToken),
            RiskPrediction: await RiskPredictionAsync(userId, cancellationToken));
    }

    // The level only, from the latest scored assessment; never the answers.
    private async Task<string?> RiskLevelAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.RiskAssessments
            .AsNoTracking()
            .Where(assessment => assessment.UserId == userId && ScoredRiskLevels.Contains(assessment.RiskLevel))
            .OrderByDescending(assessment => assessment.AssessedAt)
            .Select(assessment => assessment.RiskLevel)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<IReadOnlyList<string>?> PendingTasksAsync(
        Guid userId, DateOnly today, int max, CancellationToken cancellationToken)
    {
        var hasPlan = await database.ActionPlans
            .AnyAsync(plan => plan.UserId == userId && plan.Status == ActionPlanStatuses.Active, cancellationToken);

        if (!hasPlan)
        {
            return null;
        }

        return await database.ActionPlanTasks
            .AsNoTracking()
            .Where(task => task.ActionPlan.UserId == userId
                && task.ActionPlan.Status == ActionPlanStatuses.Active
                && task.DueDate == today
                && !task.IsCompleted)
            .OrderBy(task => task.CreatedAt)
            .Select(task => task.Title)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    private async Task<DiaryWeekContext?> DiaryWeekAsync(
        Guid userId, DateOnly today, ChatOptions settings, CancellationToken cancellationToken)
    {
        var from = today.AddDays(-(settings.DiaryWindowDays - 1));

        // The note and what-helped are never selected, so they cannot leak.
        var entries = await database.JournalEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId && entry.EntryDate >= from && entry.EntryDate <= today)
            .Select(entry => new { entry.EntryDate, entry.Mood, entry.Craving, entry.UsedToday, entry.EncryptedTriggers })
            .ToListAsync(cancellationToken);

        if (entries.Count == 0)
        {
            return null;
        }

        return new DiaryWeekContext(
            entries.Count,
            Math.Round(entries.Average(entry => entry.Mood), 1),
            Math.Round(entries.Average(entry => entry.Craving), 1),
            entries.Where(entry => entry.UsedToday).Select(entry => entry.EntryDate).Distinct().Count(),
            TopPresetTriggers(entries.Select(entry => entry.EncryptedTriggers), settings.TopTriggers));
    }

    private IReadOnlyList<string>? TopPresetTriggers(IEnumerable<byte[]?> encryptedTriggers, int max)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var ciphertext in encryptedTriggers)
        {
            DiaryTags tags;

            try
            {
                tags = DiaryTagsEncryption.Decrypt(encryption, ciphertext);
            }
            catch (DecryptionException)
            {
                logger.LogWarning("A diary entry's triggers could not be decrypted and were left out of the chat context.");
                continue;
            }

            // Typed tags are free text and are dropped; presets are counted once per entry.
            foreach (var preset in tags.Tags.Select(DiaryTagPresets.TriggerPreset).OfType<string>().Distinct())
            {
                counts[preset] = counts.GetValueOrDefault(preset) + 1;
            }
        }

        if (counts.Count == 0)
        {
            return null;
        }

        return
        [
            .. counts
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => DiaryTagPresets.TriggerRank(pair.Key))
                .Take(max)
                .Select(pair => pair.Key),
        ];
    }

    private async Task<IReadOnlyList<string>?> InsightsAsync(Guid userId, int max, CancellationToken cancellationToken)
    {
        var stored = await database.DiaryInsights
            .AsNoTracking()
            .Where(row => row.UserId == userId && row.Status == DiaryInsightStatuses.Ok)
            .Select(row => row.Insights)
            .FirstOrDefaultAsync(cancellationToken);

        var statements = stored?.Insights
            .Select(insight => insight.Statement)
            .Where(DiaryTagPresets.QuotesOnlyPresets)
            .Take(max)
            .ToList();

        return statements is { Count: > 0 } ? statements : null;
    }

    private async Task<IReadOnlyList<string>?> EmotionTrendAsync(Guid userId, int count, CancellationToken cancellationToken)
    {
        var newestFirst = await database.Messages
            .AsNoTracking()
            .Where(message => message.Conversation.UserId == userId
                && message.Role == MessageRoles.User
                && message.EmotionTag != null)
            .OrderByDescending(message => message.CreatedAt)
            .Take(count)
            .Select(message => message.EmotionTag!)
            .ToListAsync(cancellationToken);

        newestFirst.Reverse();

        return newestFirst.Count > 0 ? newestFirst : null;
    }

    // Days without use over the same range the dashboard reads, by the
    // dashboard's own rule (ProgressStreak). No snapshot at all is unknown.
    private async Task<int?> StreakDaysAsync(Guid userId, DateOnly today, CancellationToken cancellationToken)
    {
        var from = today.AddDays(-(ProgressRanges.Days(ProgressRanges.Default) - 1));

        var snapshots = await database.ProgressSnapshots
            .AsNoTracking()
            .Where(snapshot => snapshot.UserId == userId && snapshot.SnapshotDate >= from && snapshot.SnapshotDate <= today)
            .Select(snapshot => new { snapshot.SnapshotDate, snapshot.UsedToday })
            .ToListAsync(cancellationToken);

        return snapshots.Count == 0
            ? null
            : ProgressStreak.DaysWithoutUse([.. snapshots.Select(snapshot => (snapshot.SnapshotDate, snapshot.UsedToday))]);
    }

    private async Task<string?> RiskPredictionAsync(Guid userId, CancellationToken cancellationToken)
    {
        var stored = await database.RiskPredictions
            .AsNoTracking()
            .Where(row => row.UserId == userId && row.Status == RiskPredictionStatuses.Ok)
            .Select(row => row.Prediction)
            .FirstOrDefaultAsync(cancellationToken);

        return RiskPredictionCategories.IsKnown(stored) ? stored : null;
    }
}
