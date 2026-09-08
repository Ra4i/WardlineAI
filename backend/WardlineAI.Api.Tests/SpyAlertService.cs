using System.Collections.Concurrent;

namespace WardlineAI.Api.Tests;

// Records every call instead of sending anything, so a test can assert an
// alert was actually raised rather than merely logged.
public sealed class SpyAlertService : IAlertService
{
    private readonly ConcurrentBag<Guid> _inactivityAlerts = [];

    public IReadOnlyCollection<Guid> InactivityAlerts => _inactivityAlerts;

    public Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _inactivityAlerts.Add(userId);

        return Task.CompletedTask;
    }
}
