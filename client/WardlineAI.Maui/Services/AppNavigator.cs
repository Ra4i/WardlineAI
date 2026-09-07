namespace WardlineAI.Maui.Services;

// Every navigation in the app goes through here rather than calling
// Shell.GoToAsync directly.
//
// Shell throws on a route it cannot resolve, and an unhandled exception out of
// a navigation is an app crash on Android. Once push notifications carry deep
// links (TASK-025) the route will be coming from outside the app, so "the route
// does not exist" stops being a programming error and becomes ordinary input.
public static class AppNavigator
{
    public static Task<bool> GoAsync(string? route) => GoAsync(route, Shell.Current);

    // Popping the pushed screen, rather than navigating to a named one. It has
    // no route to check — ".." means "wherever this was pushed from" — so it
    // gets its own method instead of being smuggled through IsKnown.
    public static async Task<bool> GoBackAsync(Shell? shell = null)
    {
        shell ??= Shell.Current;

        if (shell is null)
        {
            return false;
        }

        try
        {
            await shell.GoToAsync("..");
            return true;
        }
        catch (Exception)
        {
            // Nothing to pop: the screen is the root of its tab. Staying put is
            // the right answer, and it is not worth a crash.
            return false;
        }
    }

    // Shell passed in rather than read from Shell.Current so the caller — and a
    // future test on a device — can be explicit about which shell it means.
    public static async Task<bool> GoAsync(string? route, Shell? shell)
    {
        // Checked before Shell sees it: an unknown route must not navigate at
        // all, rather than navigate and fail somewhere less obvious.
        if (shell is null || !AppRoutes.IsKnown(route))
        {
            return false;
        }

        // Declared routes are ShellContent — a tab, or one of the two pre-mode
        // screens — and switching to one needs Shell's absolute "//" form, per
        // AppRoutes' own contract. Given bare, as every dashboard card's route
        // is, GoToAsync resolves it relative to wherever the user already is
        // instead of switching, and silently does nothing useful. Detail
        // routes are pushed onto that stack and must stay exactly as given, or
        // "//" would reset the stack instead of adding to it.
        var destination = AppRoutes.Declared.Contains(AppRoutes.Normalise(route), StringComparer.Ordinal)
            ? $"//{AppRoutes.Normalise(route)}"
            : route!;

        try
        {
            await shell.GoToAsync(destination);
            return true;
        }
        catch (Exception)
        {
            // A registered route can still fail to resolve — a deep link with
            // parameters a page rejects, say. The user stays where they are.
            return false;
        }
    }
}
