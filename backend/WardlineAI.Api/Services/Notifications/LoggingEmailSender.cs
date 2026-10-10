namespace WardlineAI.Api.Services.Notifications;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public bool IsConfigured => false;

    public Task<EmailSendResult> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Email delivery is not configured (set Email:ApiKey). "
            + "An SOS alert to a trusted contact was not sent.");

        return Task.FromResult(EmailSendResult.Permanent);
    }
}
