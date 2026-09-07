using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Progress;

namespace WardlineAI.Api.Services.Progress;

// Turns one day's diary and task completions into one progress_snapshots row
// per user who had either.
//
// A user is rolled up for a day only if that day gave the app something to say
// about them — a diary entry, or a task due. A day with neither produces no
// row and no gap worth showing: there is nothing to leave a gap in, since the
// app never expected anything of that user on that day. A user WHO IS rolled
// up gets every column the day could have filled in, and null for the ones it
// could not — see ProgressSnapshot for why that split matters to the chart.
public sealed class ProgressRollupService(
    WardlineDbContext database,
    IOptions<ProgressOptions> options,
    TimeProvider clock,
    ILogger<ProgressRollupService> logger)
{
    private readonly ProgressOptions _options = options.Value;

    // Rolls up yesterday, UTC — the day that just finished, so a sweep run
    // early tonight is not still watching a day with hours left to write in.
    public Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var yesterday = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);

        return RollUpDayAsync(yesterday, cancellationToken);
    }

    // One day, for every user it applies to. Public and day-parameterised
    // rather than only reachable through RunOnceAsync, so a test can roll up a
    // specific day without moving the clock — the same seam TaskAdaptationJob
    // and DiaryInsightsJob leave through RunOnceAsync, one level more direct
    // because a rollup is about a day rather than about "now".
    //
    // Idempotent: run twice for the same day and the second run updates the
    // rows the first wrote rather than adding to them — see the unique index
    // on (user_id, snapshot_date) in WardlineDbContext, which is what makes
    // that true even if this were ever called concurrently for the same day.
    public async Task<int> RollUpDayAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var userIds = await UsersWithSignalAsync(day, cancellationToken);

        if (userIds.Count > _options.MaxUsersPerRun)
        {
            logger.LogWarning(
                "{Day} has {UserCount} users with a signal, above the {Limit} cap; "
                + "the rest will be picked up by tomorrow's sweep missing today.",
                day, userIds.Count, _options.MaxUsersPerRun);

            userIds = [.. userIds.Order().Take(_options.MaxUsersPerRun)];
        }

        var now = clock.GetUtcNow();
        var rolled = 0;

        foreach (var userId in userIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await RollUpUserAsync(userId, day, now, cancellationToken);
                rolled++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One person's row is not the rest of the night's.
                logger.LogError(
                    exception,
                    "Could not roll up progress for user {UserId} on {Day}. Continuing with the rest.",
                    userId, day);
            }
        }

        return rolled;
    }

    // Every user with a diary entry that day, or a task due that day, across
    // every plan they have ever had — a superseded plan's tasks were still
    // real homework on the day they were due.
    private async Task<List<Guid>> UsersWithSignalAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var diaryUsers = database.JournalEntries
            .Where(entry => entry.EntryDate == day)
            .Select(entry => entry.UserId);

        var taskUsers = database.ActionPlanTasks
            .Where(task => task.DueDate == day)
            .Select(task => task.ActionPlan.UserId);

        return await diaryUsers.Union(taskUsers).ToListAsync(cancellationToken);
    }

    private async Task RollUpUserAsync(
        Guid userId, DateOnly day, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entries = await database.JournalEntries
            .Where(entry => entry.UserId == userId && entry.EntryDate == day)
            .Select(entry => new { entry.Mood, entry.Craving, entry.UsedToday })
            .ToListAsync(cancellationToken);

        var tasksDue = await database.ActionPlanTasks
            .Where(task => task.ActionPlan.UserId == userId && task.DueDate == day)
            .Select(task => task.IsCompleted)
            .ToListAsync(cancellationToken);

        var snapshot = await database.ProgressSnapshots
            .FirstOrDefaultAsync(row => row.UserId == userId && row.SnapshotDate == day, cancellationToken);

        if (snapshot is null)
        {
            snapshot = new ProgressSnapshot { UserId = userId, SnapshotDate = day, CreatedAt = now };

            database.ProgressSnapshots.Add(snapshot);
        }

        // Rounded to the nearest whole number on each scale rather than kept as
        // a fraction: DiaryScales is an integer scale, and the chart reads a
        // day's mood the same way an entry's mood is read.
        snapshot.Mood = entries.Count > 0
            ? (int)Math.Round(entries.Average(entry => entry.Mood), MidpointRounding.AwayFromZero)
            : null;

        snapshot.Craving = entries.Count > 0
            ? (int)Math.Round(entries.Average(entry => entry.Craving), MidpointRounding.AwayFromZero)
            : null;

        snapshot.UsedToday = entries.Count > 0
            ? entries.Any(entry => entry.UsedToday)
            : null;

        snapshot.TasksTotal = tasksDue.Count > 0 ? tasksDue.Count : null;
        snapshot.TasksCompleted = tasksDue.Count > 0 ? tasksDue.Count(isCompleted => isCompleted) : null;

        // SleepHours and ActivityMinutes are deliberately untouched here: the
        // rollup owns the diary and task columns, not these, so a value a
        // future manual-entry feature stored is never overwritten by a sweep
        // that has no signal of its own to offer for them.
        snapshot.UpdatedAt = now;

        await database.SaveChangesAsync(cancellationToken);
    }
}
