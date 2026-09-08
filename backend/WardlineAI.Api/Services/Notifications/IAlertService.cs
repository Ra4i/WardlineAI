namespace WardlineAI.Api.Services.Notifications;

// TASK-025 STUB: push delivery — device tokens, providers, retry policy — is
// entirely TASK-025's to build. This interface is the seam TASK-023's
// inactivity sweep calls into so that work never has to exist for the sweep
// itself to be finished, tested and correct: SafeModeInactivityService decides
// *when* an alert is due and calls this exactly once per breach; what happens
// after that call is somebody else's feature.
public interface IAlertService
{
    // The one alert TASK-023 needs: a user's Safe Mode session has gone quiet
    // longer than the threshold they set. userId is deliberately the only
    // content — no location, no contact details — the same reasoning
    // SessionTokenService uses for what it puts in a token.
    Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default);
}
