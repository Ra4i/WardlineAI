using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Progress;

public sealed class ProgressRollupService(
    WardlineDbContext database,
    IOptions<ProgressOptions> options,
    TimeProvider clock,
    ILogger<ProgressRollupService> logger)
{
    private readonly ProgressOptions _options = options.Value;

    public Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        // Rolls up the previous day: today is still being written to.
        var yesterday =DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);

        return RollUpDayAsync(yesterday, cancellationToken);
    }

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
                // One user's bad data must not stop everyone else's rollup.
                logger.LogError(
                    exception,
                    "Could not roll up progress for user {UserId} on {Day}. Continuing with the rest.",
                    userId, day);
            }
        }

        return rolled;
    }

    // One person's day only, for callers (the demo seeder) that must not touch
    // anyone else's snapshots.
    public Task RollUpUserDayAsync(Guid userId, DateOnly day, CancellationToken cancellationToken = default) =>
        RollUpUserAsync(userId, day, clock.GetUtcNow(), cancellationToken);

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

        // Upsert, so re-running a day is idempotent. Null fields mean "no data
        // that day", which is different from a zero.
        var snapshot = await database.ProgressSnapshots
            .FirstOrDefaultAsync(row => row.UserId == userId && row.SnapshotDate == day, cancellationToken);

        if (snapshot is null)
        {
            snapshot = new ProgressSnapshot { UserId = userId, SnapshotDate = day, CreatedAt = now };

            database.ProgressSnapshots.Add(snapshot);
        }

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

        snapshot.UpdatedAt = now;

        await database.SaveChangesAsync(cancellationToken);
    }
}
