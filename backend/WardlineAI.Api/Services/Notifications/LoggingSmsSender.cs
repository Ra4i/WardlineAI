namespace WardlineAI.Api.Services.Notifications;

public sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public bool IsConfigured => false;

    public Task<bool> SendAsync(
        string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "SMS delivery is not configured (no provider chosen — see ISmsSender). "
            + "An SOS alert to a trusted contact was not sent.");

        return Task.FromResult(false);
    }
}
