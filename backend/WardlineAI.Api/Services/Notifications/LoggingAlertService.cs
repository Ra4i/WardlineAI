namespace WardlineAI.Api.Services.Notifications;

// The only implementation until TASK-025 lands. It sends nothing anywhere —
// there is no device to reach yet — but it does record that an alert was due,
// so the inactivity sweep is observable in the logs today rather than being
// silently correct with no way to check.
public sealed class LoggingAlertService(ILogger<LoggingAlertService> logger) : IAlertService
{
    public Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Safe Mode inactivity alert due for user {UserId}. "
            + "No delivery channel exists yet — see TASK-025.",
            userId);

        return Task.CompletedTask;
    }
}
