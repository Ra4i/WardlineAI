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

        try
        {
            await shell.GoToAsync(route!);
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
