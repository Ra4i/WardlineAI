namespace WardlineAI.Maui.Services;

using WardlineAI.Maui.Services.Disclaimer;

public sealed class StartupRouter(SessionService session, ProfileService profile, IDisclaimerConsentStore disclaimer)
{
    public async Task<string> ResolveStartRouteAsync(CancellationToken cancellationToken = default)
    {
        await session.InitializeAsync(cancellationToken);

        if (!disclaimer.HasAccepted)
        {
            return $"//{AppRoutes.Disclaimer}";
        }

        return await ResolveAfterDisclaimerAsync(cancellationToken);
    }

    // Where the disclaimer hands over. No mode at all is the one thing that
    // means "new here", so that is when the first screen with the account
    // choices is shown; anybody who has already chosen one is a returning user
    // and goes straight in, exactly as before.
    public async Task<string> ResolveAfterDisclaimerAsync(CancellationToken cancellationToken = default)
    {
        var mode = await profile.GetModeAsync(cancellationToken);

        return mode is null ? $"//{AppRoutes.Welcome}" : RouteFor(mode);
    }

    // Where all three of the first screen's choices end up, and where a login
    // lands: the account's own mode, or the choice of one. Never back to the
    // first screen, which is what keeps the three choices from looping.
    public async Task<string> ResolveAfterWelcomeAsync(CancellationToken cancellationToken = default) =>
        RouteFor(await profile.GetModeAsync(cancellationToken));

    // A stored mode that is no longer offered (Friend) goes back to selection.
    private static string RouteFor(AppMode? mode) =>
        mode is { } chosen && AppModes.IsSelectable(chosen)
            ? AppRoutes.AbsoluteFor(chosen)
            : $"//{AppRoutes.ModeSelection}";
}
