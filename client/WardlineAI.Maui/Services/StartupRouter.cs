namespace WardlineAI.Maui.Services;

using WardlineAI.Maui.Services.Disclaimer;

// Decides where the app opens. Mode lives on the server, so this is also what
// makes a chosen mode survive a reinstall, not just a restart.
public sealed class StartupRouter(SessionService session, ProfileService profile, IDisclaimerConsentStore disclaimer)
{
    public async Task<string> ResolveStartRouteAsync(CancellationToken cancellationToken = default)
    {
        // Must come first: /profile is authenticated, and on a fresh install
        // there is no token yet.
        await session.InitializeAsync(cancellationToken);

        // The disclaimer gates everything else — TASK-006a — and, like mode
        // selection below it, is shown exactly once: every later launch of an
        // already-accepted device routes straight past it.
        if (!disclaimer.HasAccepted)
        {
            return $"//{AppRoutes.Disclaimer}";
        }

        return await ResolveAfterDisclaimerAsync(cancellationToken);
    }

    // The rest of ResolveStartRouteAsync, split out so DisclaimerPage can call
    // it the moment it marks the disclaimer accepted without this re-running
    // session.InitializeAsync — that call already happened once, above, on
    // this same launch.
    public async Task<string> ResolveAfterDisclaimerAsync(CancellationToken cancellationToken = default)
    {
        var mode = await profile.GetModeAsync(cancellationToken);

        // Mode selection is shown exactly once — on every later launch the
        // stored mode routes straight past it.
        return mode is { } chosen ? AppRoutes.AbsoluteFor(chosen) : $"//{AppRoutes.ModeSelection}";
    }
}
