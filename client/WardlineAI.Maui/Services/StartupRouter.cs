namespace WardlineAI.Maui.Services;

// Decides where the app opens. Mode lives on the server, so this is also what
// makes a chosen mode survive a reinstall, not just a restart.
public sealed class StartupRouter(SessionService session, ProfileService profile)
{
    public async Task<string> ResolveStartRouteAsync(CancellationToken cancellationToken = default)
    {
        // Must come first: /profile is authenticated, and on a fresh install
        // there is no token yet.
        await session.InitializeAsync(cancellationToken);

        var mode = await profile.GetModeAsync(cancellationToken);

        // Mode selection is shown exactly once — on every later launch the
        // stored mode routes straight past it.
        return mode is { } chosen ? ModeRoutes.AbsoluteFor(chosen) : $"//{ModeRoutes.ModeSelection}";
    }
}
