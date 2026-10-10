namespace WardlineAI.Api.Services.Notifications;

public interface IEmailSender
{
    // False for the logging stub, so callers skip a channel that cannot deliver
    // instead of spending retries on it.
    bool IsConfigured => true;

    Task<EmailSendResult> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default);
}
