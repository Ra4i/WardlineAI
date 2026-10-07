using System.Collections.Concurrent;

namespace WardlineAI.Api.Tests;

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
