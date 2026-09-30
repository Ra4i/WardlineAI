using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Gamification;

public sealed class ChallengeAssignmentService(
    WardlineDbContext database, TimeProvider clock, ILogger<ChallengeAssignmentService> logger)
{
    public const int ChallengesPerDay = 3;

    public Task<int> RunOnceAsync(CancellationToken cancellationToken = default) =>
        AssignDayAsync(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), cancellationToken);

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
                logger.LogError(
                    exception, "Could not assign challenges for user {UserId} on {Day}. Continuing.", userId, day);
            }
        }

        return assignedCount;
    }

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
