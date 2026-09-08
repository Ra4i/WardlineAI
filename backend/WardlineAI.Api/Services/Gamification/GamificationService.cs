using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Gamification;

namespace WardlineAI.Api.Services.Gamification;

// Awards points for the events TASK-026 names, and evaluates every badge's
// condition afterwards. Called inline, in the same request as the event it
// rewards — unlike diary insights or SOS notification, nothing here makes a
// network call, so there is no reason to push it onto a queue.
//
// Every caller wraps this in a try/catch: a failure awarding a point or a
// badge must never break the task completion, diary save, assessment
// submission, trusted-contact creation or SOS trigger that earned it — see
// each controller's own comment at the call site.
public sealed class GamificationService(WardlineDbContext database, TimeProvider clock)
{
    public async Task AwardPointsAsync(Guid userId, int points, CancellationToken cancellationToken = default)
    {
        var record = await database.UserPoints
            .FirstOrDefaultAsync(existing => existing.UserId == userId, cancellationToken);

        if (record is null)
        {
            record = new UserPoints { UserId = userId, TotalPoints = 0, Level = 1 };
            database.UserPoints.Add(record);
        }

        record.TotalPoints += points;
        record.Level = GamificationLevels.Calculate(record.TotalPoints).Level;
        record.UpdatedAt = clock.GetUtcNow();

        await database.SaveChangesAsync(cancellationToken);
    }

    // Checks every badge not yet awarded to this user against their current
    // counts, and awards whichever now qualify. Returns the badges newly
    // awarded by this call, so a caller that wants to celebrate one can.
    //
    // Idempotent by construction, not merely by convention: the unique
    // (user_id, badge_id) index — see WardlineDbContext — is what actually
    // makes a badge impossible to award twice, even if two requests for the
    // same user evaluate at once. The catch below is what keeps that race
    // from surfacing as a 500 rather than as "someone else got there first".
    public async Task<IReadOnlyList<Badge>> EvaluateBadgesAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        var alreadyAwarded = await database.UserBadges
            .Where(userBadge => userBadge.UserId == userId)
            .Select(userBadge => userBadge.BadgeId)
            .ToListAsync(cancellationToken);

        var awardedIds = alreadyAwarded.ToHashSet();

        var candidates = await database.Badges
            .Where(badge => !awardedIds.Contains(badge.Id))
            .ToListAsync(cancellationToken);

        var newlyAwarded = new List<Badge>();
        var now = clock.GetUtcNow();

        foreach (var badge in candidates)
        {
            if (!GamificationConditions.TryParse(badge.Conditions, out var countName, out var threshold))
            {
                continue;
            }

            if (await CountAsync(countName, userId, cancellationToken) < threshold)
            {
                continue;
            }

            database.UserBadges.Add(new UserBadge { UserId = userId, BadgeId = badge.Id, AwardedAt = now });
            newlyAwarded.Add(badge);
        }

        if (newlyAwarded.Count == 0)
        {
            return newlyAwarded;
        }

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent evaluation for the same user already inserted one
            // of these — the unique index refused the second insert. Nothing
            // here can tell which one without re-reading, and it does not
            // matter: the badge is awarded either way, just not by this call.
            foreach (var entry in database.ChangeTracker.Entries<UserBadge>()
                         .Where(entry => entry.State == EntityState.Added)
                         .ToList())
            {
                entry.State = EntityState.Detached;
            }

            return [];
        }

        return newlyAwarded;
    }

    // Every count name a badge's conditions may name — see
    // GamificationConditions and the badges TASK-002 seeded.
    private async Task<int> CountAsync(string countName, Guid userId, CancellationToken cancellationToken) =>
        countName switch
        {
            "journal_entries_count" => await database.JournalEntries
                .CountAsync(entry => entry.UserId == userId, cancellationToken),

            "streak_days" => await LongestJournalingStreakAsync(userId, cancellationToken),

            "action_plans_completed" => await database.ActionPlans
                .Where(plan => plan.UserId == userId)
                .CountAsync(plan => plan.Tasks.Any() && plan.Tasks.All(task => task.IsCompleted), cancellationToken),

            "sos_events_count" => await database.SosEvents
                .CountAsync(sosEvent => sosEvent.UserId == userId, cancellationToken),

            "trusted_contacts_count" => await database.TrustedContacts
                .CountAsync(contact => contact.UserId == userId, cancellationToken),

            // Not a count this build knows about — see GamificationConditions.
            _ => 0,
        };

    // The longest run of calendar-consecutive days that ever had a journal
    // entry, over the whole history — not merely the run ending today. A
    // streak badge, once genuinely earned, must not depend on the streak
    // still being unbroken at the moment someone else's action happens to
    // trigger evaluation.
    private async Task<int> LongestJournalingStreakAsync(Guid userId, CancellationToken cancellationToken)
    {
        var dates = await database.JournalEntries
            .Where(entry => entry.UserId == userId)
            .Select(entry => entry.EntryDate)
            .Distinct()
            .OrderBy(date => date)
            .ToListAsync(cancellationToken);

        var longest = 0;
        var current = 0;
        DateOnly? previous = null;

        foreach (var date in dates)
        {
            current = previous is { } prior && prior.AddDays(1) == date ? current + 1 : 1;
            longest = Math.Max(longest, current);
            previous = date;
        }

        return longest;
    }
}
