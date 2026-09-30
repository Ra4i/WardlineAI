using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Gamification;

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
            // A badge with a malformed condition is skipped, not fatal.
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
            // Most likely a concurrent evaluation awarded the same badge and hit
            // the unique index. Drop our pending rows so the context stays usable;
            // the other request's award stands.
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

            _ => 0,
        };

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
