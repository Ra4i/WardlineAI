namespace WardlineAI.Maui.Services;

public enum AppMode
{
    Problem,
    Parent,
}

public static class AppModes
{
    public const string Problem = "problem";
    public const string Parent = "parent";

    public static IReadOnlyList<AppMode> All { get; } = [AppMode.Problem, AppMode.Parent];

    public static string ToWire(AppMode mode) => mode switch
    {
        AppMode.Problem => Problem,
        AppMode.Parent => Parent,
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
            default:
                mode = default;
                return false;
        }
    }
}
