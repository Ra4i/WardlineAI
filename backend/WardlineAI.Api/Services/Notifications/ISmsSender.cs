namespace WardlineAI.Api.Services.Notifications;

public interface ISmsSender
{
    // False for the logging stub, so callers skip a channel that cannot deliver
    // instead of spending retries on it.
    bool IsConfigured => true;

    Task<bool> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}
