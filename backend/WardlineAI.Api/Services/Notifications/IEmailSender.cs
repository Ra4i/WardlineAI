namespace WardlineAI.Api.Services.Notifications;

// PROVIDER DECISION PENDING — see ISmsSender. Email is the fallback channel
// SosNotificationService tries when SMS is exhausted or a contact has no
// phone number; no email provider (SMTP relay, SendGrid, SES, ...) has been
// chosen yet either.
public interface IEmailSender
{
    Task<bool> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default);
}
