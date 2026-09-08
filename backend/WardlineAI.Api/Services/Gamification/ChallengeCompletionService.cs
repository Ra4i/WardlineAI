using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Gamification;

namespace WardlineAI.Api.Services.Gamification;

// Advances whatever of today's challenges are mapped to the event that just
// happened. Declarative by construction: this switches on the event type
// itself, never on a specific challenge's code — the same rule
// GamificationConditions follows for badge conditions, so a challenge that
// reuses an existing event type needs no change here.
//
// Called inline, in the same request as the event it completes — the same
// arrangement GamificationService uses for points and badges, and for the
// same reason: nothing here makes a network call.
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
