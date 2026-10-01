namespace WardlineAI.Api.Services.Notifications;

public interface IAlertService
{
    Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default);
}
