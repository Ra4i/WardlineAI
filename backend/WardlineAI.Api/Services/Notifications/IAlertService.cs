namespace WardlineAI.Api.Services.Notifications;

// The seam TASK-023's inactivity sweep calls into, so SafeModeInactivityService
// never has to know how an alert actually gets delivered — only *when* one is
// due. It calls this exactly once per breach; what happens after that call is
// SafeModeAlertService's job (see that class), which routes it through the
// same tracked SMS/email path SOS notifications use.
public interface IAlertService
{
    // The one alert TASK-023 needs: a user's Safe Mode session has gone quiet
    // longer than the threshold they set. userId is deliberately the only
    // content — no location, no contact details — the same reasoning
    // SessionTokenService uses for what it puts in a token.
    Task SendInactivityAlertAsync(Guid userId, CancellationToken cancellationToken = default);
}
