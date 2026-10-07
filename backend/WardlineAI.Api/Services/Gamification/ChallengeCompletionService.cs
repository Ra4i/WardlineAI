using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Gamification;

public sealed class ChallengeCompletionService(WardlineDbContext database, TimeProvider clock)
{
    public async Task NotifyEventAsync(
        Guid userId, ChallengeEventType eventType, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var assignments = await database.DailyChallengeAssignments
            .Include(assignment => assignment.ChallengeTemplate)
            .Where(assignment =>
                assignment.UserId == userId
                && assignment.AssignedDate == today
                && !assignment.IsCompleted
                && assignment.ChallengeTemplate.CompletionEvent == eventType)
            .ToListAsync(cancellationToken);

        if (assignments.Count == 0)
        {
            return;
        }

        var now = clock.GetUtcNow();

        foreach (var assignment in assignments)
        {
            assignment.Progress += 1;
            assignment.UpdatedAt = now;

            if (assignment.Progress >= assignment.ChallengeTemplate.RequiredCount)
            {
                assignment.IsCompleted = true;
                assignment.CompletedAt = now;
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
