namespace WardlineAI.Maui.Services;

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

    // Friend mode is unfinished (empty guidance and chat tabs). Flip to true to
    // offer it again; all of its code is still in place.
    public const bool FriendModeEnabled = false;

    // A prefix of All, so a Selectable index is also a valid All index.
    public static IReadOnlyList<AppMode> Selectable { get; } =
        [AppMode.Problem, AppMode.Parent, .. FriendModeEnabled ? new[] { AppMode.Friend } : []];

    public static bool IsSelectable(AppMode mode) => Selectable.Contains(mode);

    public static string ToWire(AppMode mode) => mode switch
    {
        AppMode.Problem => Problem,
        AppMode.Parent => Parent,
        AppMode.Friend => Friend,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };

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
