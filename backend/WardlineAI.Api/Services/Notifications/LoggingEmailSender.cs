namespace WardlineAI.Api.Services.Notifications;

// The only registered IEmailSender until a provider is chosen — see
// IEmailSender and LoggingSmsSender's own note.
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<bool> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Email delivery is not configured (no provider chosen — see IEmailSender). "
            + "An SOS alert to a trusted contact was not sent.");

        return Task.FromResult(false);
    }
}
