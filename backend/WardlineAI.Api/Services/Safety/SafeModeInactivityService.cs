using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Safety;

public sealed class SafeModeInactivityService(
    WardlineDbContext database,
    IAlertService alerts,
    IOptions<SafeModeOptions> options,
    TimeProvider clock)
{
    public async Task<int> CheckOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();

        var candidates = await database.SafeModeStatuses
            .Where(status => status.IsActive
                && status.LastAlertSentAt == null
                && status.LastActivityAt != null)
            .ToListAsync(cancellationToken);

        var breached = candidates
            .Where(status => status.LastActivityAt!.Value.AddMinutes(options.Value.EffectiveThreshold(status.InactivityThresholdMinutes)) <= now)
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
