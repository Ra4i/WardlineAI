namespace WardlineAI.Api.Services.Notifications;

public interface IEmailSender
{
    Task<bool> SendAsync(
        string emailAddress, string subject, string body, CancellationToken cancellationToken = default);
}
