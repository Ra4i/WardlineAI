namespace WardlineAI.Maui.Services;

// Mirrors WardlineAI.Api.Entities.UserMode. A closed set, not a string:
// dashboards, navigation and the AI persona all branch on it.
public enum AppMode
{
    Problem,
    Parent,
    Friend,
}

public static class AppModes
{
    public const string Problem = "problem";
    public const string Parent = "parent";
    public const string Friend = "friend";

    public static IReadOnlyList<AppMode> All { get; } = [AppMode.Problem, AppMode.Parent, AppMode.Friend];

    public static string ToWire(AppMode mode) => mode switch
    {
        AppMode.Problem => Problem,
        AppMode.Parent => Parent,
        AppMode.Friend => Friend,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };

    // The position a mode sits at in All, or -1 for no mode at all. Mirrors
    // Languages.IndexOf and exists for the same caller: a picker that has to
    // show "nothing selected" rather than guess when there is no mode yet.
    public static int IndexOf(AppMode? mode)
    {
        if (mode is not { } value)
        {
            return -1;
        }

        for (var index = 0; index < All.Count; index++)
        {
            if (All[index] == value)
            {
                return index;
            }
        }

        return -1;
    }

    public static bool TryParse(string? value, out AppMode mode)
    {
        switch (value)
        {
            case Problem:
                mode = AppMode.Problem;
                return true;
            case Parent:
                mode = AppMode.Parent;
                return true;
            case Friend:
                mode = AppMode.Friend;
                return true;
            default:
                mode = default;
                return false;
        }
    }
}
