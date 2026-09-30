namespace WardlineAI.Api.Services.Notifications;

public interface ISmsSender
{
    Task<bool> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}
