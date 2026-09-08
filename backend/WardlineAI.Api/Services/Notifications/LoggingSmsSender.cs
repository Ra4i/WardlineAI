namespace WardlineAI.Api.Services.Notifications;

// The only registered ISmsSender until a vendor is chosen and configured —
// see ISmsSender. Deliberately returns false rather than true: pretending to
// send would make sos_events.delivery_status lie about whether anyone was
// actually reached.
public sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public Task<bool> SendAsync(
        string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "SMS delivery is not configured (no provider chosen — see ISmsSender). "
            + "An SOS alert to a trusted contact was not sent.");

        return Task.FromResult(false);
    }
}
