using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.RiskPrediction;

public sealed class RiskPredictionService(
    WardlineDbContext database,
    AiServiceClient aiService,
    IOptions<RiskPredictionOptions> options,
    TimeProvider clock,
    ILogger<RiskPredictionService> logger)
{
    private readonly RiskPredictionOptions _options = options.Value;

    public async Task<bool> RefreshAsync(
        Guid userId,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var today = Today(now);
        var from = today.AddDays(-_options.WindowDays);

        var existing = await database.RiskPredictions
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

        var diaryCount = await database.JournalEntries
            .CountAsync(entry => entry.UserId == userId && entry.EntryDate >= from, cancellationToken);

        if (diaryCount == 0)
        {
            return false;
        }

        if (!force && existing is not null && !existing.IsStaleAt(now, MinimumInterval))
        {
            return false;
        }

        var diary = await DiaryWindowAsync(userId, from, cancellationToken);
        var chat = await ChatWindowAsync(userId, from, cancellationToken);
        var tasks = await TaskWindowAsync(userId, from, today, cancellationToken);

        var prediction = await aiService.PredictRiskAsync(diary, chat, tasks, cancellationToken);

        if (prediction is null)
        {
            return false;
        }

        Store(existing, userId, prediction, now);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogDebug(
                exception,
                "A concurrent refresh already stored a risk forecast for user {UserId}.",
                userId);

            return false;
        }

        logger.LogInformation(
            "Forecast risk from {DaysProvided} diary days for user {UserId}: {Status}, "
            + "{Prediction} at {Confidence} confidence.",
            prediction.DaysProvided,
            userId,
            prediction.Status,
            prediction.Prediction,
            prediction.Confidence);

        return true;
    }

    public async Task<int> RefreshDueAsync(CancellationToken cancellationToken = default)
    {
        var due = await DueUserIdsAsync(cancellationToken);

        logger.LogInformation("Forecasting risk for {UserCount} people.", due.Count);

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
                    "Could not forecast risk for user {UserId}. Continuing with the rest.",
                    userId);
            }
        }

        return refreshed;
    }

    public Task<RiskPredictions?> CurrentAsync(Guid userId, CancellationToken cancellationToken = default) =>
        database.RiskPredictions
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

    private TimeSpan MinimumInterval => TimeSpan.FromHours(_options.MinimumHoursBetweenRuns);

    private async Task<List<Guid>> DueUserIdsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var since = now - MinimumInterval;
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

        var taken = await database.RiskPredictions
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

    private async Task<List<PredictRiskDiaryEntry>> DiaryWindowAsync(
        Guid userId, DateOnly from, CancellationToken cancellationToken)
    {
        var rows = await database.JournalEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId && entry.EntryDate >= from)
            .OrderByDescending(entry => entry.EntryDate)
            .ThenByDescending(entry => entry.CreatedAt)
            .Take(_options.MaxDiaryEntries)
            .Select(entry => new { entry.EntryDate, entry.Mood, entry.Craving, entry.UsedToday })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PredictRiskDiaryEntry(row.EntryDate, row.Mood, row.Craving, row.UsedToday))];
    }

    private async Task<List<PredictRiskChatSignal>> ChatWindowAsync(
        Guid userId, DateOnly from, CancellationToken cancellationToken)
    {
        var fromInstant = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var rows = await database.Messages
            .AsNoTracking()
            .Where(message => message.Conversation.UserId == userId
                && message.Role == MessageRoles.User
                && message.EmotionTag != null
                && message.CreatedAt >= fromInstant)
            .OrderByDescending(message => message.CreatedAt)
            .Take(_options.MaxChatSignals)
            .Select(message => new { message.CreatedAt, message.EmotionTag })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(row => new PredictRiskChatSignal(
                DateOnly.FromDateTime(row.CreatedAt.UtcDateTime), row.EmotionTag!)),
        ];
    }

    private async Task<List<PredictRiskTaskSignal>> TaskWindowAsync(
        Guid userId, DateOnly from, DateOnly today, CancellationToken cancellationToken)
    {
        var rows = await database.ActionPlanTasks
            .AsNoTracking()
            .Where(task => task.ActionPlan.UserId == userId
                && task.DueDate != null
                && task.DueDate >= from
                && task.DueDate <= today)
            .OrderByDescending(task => task.DueDate)
            .Take(_options.MaxTaskSignals)
            .Select(task => new { task.DueDate, task.IsCompleted })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PredictRiskTaskSignal(row.DueDate!.Value, row.IsCompleted))];
    }

    private void Store(
        RiskPredictions? existing,
        Guid userId,
        RiskPredictionResult prediction,
        DateTimeOffset now)
    {
        if (existing is null)
        {
            existing = new RiskPredictions { UserId = userId };

            database.RiskPredictions.Add(existing);
        }

        existing.Status = prediction.Status;
        existing.DaysProvided = prediction.DaysProvided;
        existing.MinimumDays = prediction.MinimumDays;

        existing.Prediction = prediction.Prediction;
        existing.Confidence = prediction.Confidence;
        existing.Strategy = prediction.Strategy;

        existing.GeneratedAt = now;
        existing.UpdatedAt = now;
    }

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
