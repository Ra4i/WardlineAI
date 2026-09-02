namespace WardlineAI.Maui.Services;

// The one place that decides which screen a mode leads to. Shell routes are
// strings, so keeping the mapping here rather than inline at call sites is what
// makes "each mode navigates to a distinct screen" testable.
public static class ModeRoutes
{
    public const string ModeSelection = "mode-selection";
    public const string ProblemDashboard = "problem-dashboard";
    public const string ParentDashboard = "parent-dashboard";
    public const string FriendDashboard = "friend-dashboard";
    public const string Settings = "settings";

    public static string For(AppMode mode) => mode switch
    {
        AppMode.Problem => ProblemDashboard,
        AppMode.Parent => ParentDashboard,
        AppMode.Friend => FriendDashboard,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };

    // Shell's absolute-route form: replaces the navigation stack rather than
    // pushing onto it, so a user cannot back-navigate into mode selection after
    // choosing.
    public static string AbsoluteFor(AppMode mode) => $"//{For(mode)}";
}
