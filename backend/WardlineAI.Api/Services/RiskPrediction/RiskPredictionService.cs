using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.RiskPrediction;

// Gathers a person's recent diary, chat and task-completion history, asks the
// trained risk predictor (TASK-036/042) what it forecasts from them, and
// stores the answer.
//
// The split is the same one DiaryInsightsService keeps: this reads the rows,
// sends them, and writes back what came home. It does not decide what the
// forecast is, how confident to be in it, or how many diary days are enough
// — all of that is app/risk_predictor.py's trained model, which is genuine
// ML inference and stays in the AI service rather than moving to this
// backend the way DiaryInsightsAnalyzer/TaskAdaptationLogic did for their
// own, rule-based features.
//
// Called from exactly one place: the nightly sweep. Unlike diary insights,
// there is deliberately no on-demand path and no queue — TASK-021 requires
// this to run as a scheduled job and never inline with a live chat turn or a
// diary save, and a bundle drawn from three sources has no single save to
// hang a queue off of anyway.
public sealed class RiskPredictionService(
    WardlineDbContext database,
    AiServiceClient aiService,
    IOptions<RiskPredictionOptions> options,
    TimeProvider clock,
    ILogger<RiskPredictionService> logger)
{
    private readonly RiskPredictionOptions _options = options.Value;

    // Recomputes one person's forecast, if it is due. True if a new forecast
    // was actually stored.
    //
    // Every reason not to recompute is an ordinary state rather than a
    // failure: the forecast is recent, they have no diary at all, the AI
    // service is unavailable. All of them leave whatever is stored in place.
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

        // Counted before anything is loaded, so the common case — a person
        // whose forecast is current — costs one cheap count rather than
        // pulling a month of diary out of the database to decide against
        // using it.
        var diaryCount = await database.JournalEntries
            .CountAsync(entry => entry.UserId == userId && entry.EntryDate >= from, cancellationToken);

        if (diaryCount == 0)
        {
            // Nothing to forecast from. Not stored as a not-enough-data row
            // either: GET answers that from the absence of a row, the same
            // arrangement DiaryInsightsService keeps.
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
            // AiServiceClient has already logged why. GeneratedAt is
            // deliberately not moved forward, so the next sweep treats this
            // person as still owed a forecast rather than as one who has had
            // their turn.
            return false;
        }

        Store(existing, userId, prediction, now);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            // Two refreshes for one person raced to write their first
            // forecast — the same race DiaryInsightsService guards against,
            // and resolved the same way: the winner's forecast was taken over
            // the same history seconds earlier, so there is nothing to redo.
            logger.LogDebug(
                exception,
                "A concurrent refresh already stored a risk forecast for user {UserId}.",
                userId);

            return false;
        }

        // The category and confidence only — never the strategy sentence,
        // which is about a person's own days and has no business in a log
        // file.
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

    // The nightly sweep. Returns how many forecasts were actually retaken.
    //
    // People are taken one at a time rather than in one transaction, the same
    // as DiaryInsightsService.RefreshDueAsync: whoever fails should not cost
    // everyone else their forecast.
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

    // The current forecast, or null if none has ever been taken.
    public Task<RiskPredictions?> CurrentAsync(Guid userId, CancellationToken cancellationToken = default) =>
        database.RiskPredictions
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

    private TimeSpan MinimumInterval => TimeSpan.FromHours(_options.MinimumHoursBetweenRuns);

    // The people a sweep should look at: anyone with diary in the window
    // whose forecast is missing or stale. Diary, specifically — chat and task
    // activity without any diary cannot be forecast from at all, so they are
    // not candidates on their own, the same gate RefreshAsync applies to an
    // individual person.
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

                // Longest-unread first, so a sweep that hits MaxUsersPerRun
                // starves nobody — the same arrangement DiaryInsightsService
                // and TaskAdaptationService both use.
                .OrderBy(row => row.GeneratedAt.HasValue)
                .ThenBy(row => row.GeneratedAt)
                .ThenBy(row => row.UserId)
                .Take(_options.MaxUsersPerRun)
                .Select(row => row.UserId),
        ];
    }

    // The trailing diary window — mood, craving and whether the day was used,
    // the trained model's own feature set (see
    // app/risk_predictor_labels.build_features). The note is not selected,
    // the same as DiaryInsightsService.WindowForAsync and for the same
    // reason — it is the diary's free-text half, and nothing analyses it.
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

    // The trailing chat window: one signal per user turn that carries an
    // emotion tag — TASK-019's taxonomy, read back off the stored Message
    // row. An assistant reply carries no emotion of its own and is never
    // selected.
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

    // The trailing task window: only tasks whose day has passed, the same
    // rule TaskAdaptationService.HistoryForAsync applies — a plan's unstarted
    // days are not misses, and counting them would report someone who is
    // merely early as someone who is failing.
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

    // Replaces the stored forecast, or writes the first one — a forecast is a
    // current reading, not a history, the same as DiaryInsights.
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

        // Null together on a not-enough-data reading — AiServiceClient has
        // already refused anything else, so there is nothing further to
        // validate here.
        existing.Prediction = prediction.Prediction;
        existing.Confidence = prediction.Confidence;
        existing.Strategy = prediction.Strategy;

        existing.GeneratedAt = now;
        existing.UpdatedAt = now;
    }

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
