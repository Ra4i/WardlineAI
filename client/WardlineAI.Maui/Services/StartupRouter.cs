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

    public async Task<string> ResolveAfterDisclaimerAsync(CancellationToken cancellationToken = default)
    {
        var mode = await profile.GetModeAsync(cancellationToken);

        // A stored mode that is no longer offered (Friend) goes back to selection.
        return mode is { } chosen && AppModes.IsSelectable(chosen)
            ? AppRoutes.AbsoluteFor(chosen)
            : $"//{AppRoutes.ModeSelection}";
    }
}
