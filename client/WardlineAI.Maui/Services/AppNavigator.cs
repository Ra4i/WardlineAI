namespace WardlineAI.Maui.Services;

public static class AppNavigator
{
    public static Task<bool> GoAsync(string? route) => GoAsync(route, Shell.Current);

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
            return false;
        }
    }

    public static async Task<bool> GoAsync(string? route, Shell? shell)
    {
        if (shell is null || !AppRoutes.IsKnown(route))
        {
            return false;
        }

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
            return false;
        }
    }
}
