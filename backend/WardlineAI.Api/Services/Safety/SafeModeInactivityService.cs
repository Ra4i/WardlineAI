using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Notifications;

namespace WardlineAI.Api.Services.Safety;

// Finds every active Safe Mode session that has gone quiet longer than its own
// threshold and asks IAlertService to raise exactly one alert for it.
//
// "Exactly one" is enforced here, not by the caller: LastAlertSentAt is set in
// the same pass that finds the breach, so a sweep that runs again a minute
// later — before anyone has moved — sees an already-alerted row and skips it.
// It clears the moment activity resumes (SafeModeController.PostLocation), so
// a second, later breach of the same session still gets its own alert.
public sealed class SafeModeInactivityService(
    WardlineDbContext database, IAlertService alerts, TimeProvider clock)
{
    public async Task<int> CheckOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();

        // Filtered as far as SQL can take it — active, never yet alerted for
        // this breach, with a real reading of "last active" to compare — and
        // finished in memory only because the threshold is per row rather
        // than a single constant EF could translate into the WHERE clause.
        var candidates = await database.SafeModeStatuses
            .Where(status => status.IsActive
                && status.LastAlertSentAt == null
                && status.LastActivityAt != null)
            .ToListAsync(cancellationToken);

        var breached = candidates
            .Where(status => status.LastActivityAt!.Value.AddMinutes(status.InactivityThresholdMinutes) <= now)
            .ToList();

        foreach (var status in breached)
        {
            await alerts.SendInactivityAlertAsync(status.UserId, cancellationToken);
            status.LastAlertSentAt = now;
        }

        if (breached.Count > 0)
        {
            await database.SaveChangesAsync(cancellationToken);
        }

        return breached.Count;
    }
}
