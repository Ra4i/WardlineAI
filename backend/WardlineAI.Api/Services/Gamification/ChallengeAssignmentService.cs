using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Gamification;

namespace WardlineAI.Api.Services.Gamification;

// Assigns each active user 1-3 challenges for a day, avoiding whatever
// templates they had the day before.
//
// EnsureAssignedAsync is the one method both callers go through: the nightly
// sweep (AssignDayAsync, one call per active user) and the read path
// (GamificationController, one call for whoever asked). That is deliberate —
// TASK-027's rule that a failed nightly run must fall back to something
// other than an empty card falls out of this for free, because the read path
// does not depend on the sweep having run: a day with nothing yet gets
// assigned on the spot, whether the sweep is late, disabled, or has already
// run for everyone else.
public sealed class ChallengeAssignmentService(
    WardlineDbContext database, TimeProvider clock, ILogger<ChallengeAssignmentService> logger)
{
    public const int ChallengesPerDay = 3;

    public Task<int> RunOnceAsync(CancellationToken cancellationToken = default) =>
        AssignDayAsync(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), cancellationToken);

    // Every active user, for one day — the nightly sweep's own entry point.
    // Day-parameterised rather than only reachable through RunOnceAsync, the
    // same seam ProgressRollupService leaves through RollUpDayAsync, so a
    // test can assign a specific day without moving the clock.
    public async Task<int> AssignDayAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var userIds = await database.Users
            .Where(user => user.IsActive && user.DeletedAt == null)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        var assignedCount = 0;

        foreach (var userId in userIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var assignments = await EnsureAssignedAsync(userId, day, cancellationToken);

                if (assignments.Count > 0)
                {
                    assignedCount++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One person's assignment is not the rest of the night's —
                // the same rule ProgressRollupService follows per user.
                logger.LogError(
                    exception, "Could not assign challenges for user {UserId} on {Day}. Continuing.", userId, day);
            }
        }

        return assignedCount;
    }

    // One user, one day: whatever is already assigned, or a fresh pick if
    // nothing is. Idempotent — a second call for a day already assigned
    // returns the existing rows rather than adding to them.
    public async Task<IReadOnlyList<DailyChallengeAssignment>> EnsureAssignedAsync(
        Guid userId, DateOnly day, CancellationToken cancellationToken = default)
    {
        var existing = await database.DailyChallengeAssignments
            .Include(assignment => assignment.ChallengeTemplate)
            .Where(assignment => assignment.UserId == userId && assignment.AssignedDate == day)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            return existing;
        }

        var activeTemplates = await database.ChallengeTemplates
            .Where(template => template.IsActive)
            .ToListAsync(cancellationToken);

        var yesterday = day.AddDays(-1);

        var yesterdaysAssignments = await database.DailyChallengeAssignments
            .Include(assignment => assignment.ChallengeTemplate)
            .Where(assignment => assignment.UserId == userId && assignment.AssignedDate == yesterday)
            .ToListAsync(cancellationToken);

        var selected = activeTemplates.Count > 0
            ? ChallengeSelection.Select(
                activeTemplates,
                yesterdaysAssignments.Select(assignment => assignment.ChallengeTemplateId).ToList(),
                Random.Shared,
                ChallengesPerDay)

            // No active templates at all (the library was emptied) — reusing
            // yesterday's exact set is a safer fallback than an empty card,
            // per TASK-027's own rule.
            : yesterdaysAssignments.Select(assignment => assignment.ChallengeTemplate).ToList();

        if (selected.Count == 0)
        {
            return [];
        }

        var now = clock.GetUtcNow();

        var created = selected
            .Select(template => new DailyChallengeAssignment
            {
                UserId = userId,
                ChallengeTemplateId = template.Id,
                AssignedDate = day,
                CreatedAt = now,
                UpdatedAt = now,
                ChallengeTemplate = template,
            })
            .ToList();

        database.DailyChallengeAssignments.AddRange(created);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent call for the same user and day already inserted —
            // the unique (user_id, assigned_date, template_id) index refused
            // this one. Its answer is as good as this one's; read what it
            // wrote instead, the same recovery GamificationService's badge
            // evaluation uses for its own unique-index race.
            foreach (var entry in database.ChangeTracker.Entries<DailyChallengeAssignment>()
                         .Where(entry => entry.State == EntityState.Added)
                         .ToList())
            {
                entry.State = EntityState.Detached;
            }

            return await database.DailyChallengeAssignments
                .Include(assignment => assignment.ChallengeTemplate)
                .Where(assignment => assignment.UserId == userId && assignment.AssignedDate == day)
                .ToListAsync(cancellationToken);
        }

        return created;
    }
}
