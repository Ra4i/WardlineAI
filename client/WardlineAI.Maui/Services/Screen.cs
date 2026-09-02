namespace WardlineAI.Maui.Services;

// The kinds of screen a mode's tab bar can hold.
//
// Kept separate from the route strings on purpose: the product requirement is
// about the *set of screens* a mode offers, not about the URLs. "problem-chat"
// and "parent-chat" are two routes but one kind, and asserting "each mode's tab
// set is distinct" against mode-prefixed strings would pass trivially — every
// such string differs by construction. NavigationTests asserts the kinds.
public enum Screen
{
    Dashboard,
    Chat,
    Diary,
    Progress,
    Education,
    Gamification,
    Guidance,
}

public static class Screens
{
    public static IReadOnlyList<Screen> All { get; } =
    [
        Screen.Dashboard,
        Screen.Chat,
        Screen.Diary,
        Screen.Progress,
        Screen.Education,
        Screen.Gamification,
        Screen.Guidance,
    ];

    // Spelled out rather than lower-cased from the enum name, for the same
    // reason AppModes.ToWire is: a rename of the enum member must not silently
    // change a route that a push notification's deep link may point at.
    public static string ToSlug(Screen screen) => screen switch
    {
        Screen.Dashboard => "dashboard",
        Screen.Chat => "chat",
        Screen.Diary => "diary",
        Screen.Progress => "progress",
        Screen.Education => "education",
        Screen.Gamification => "gamification",
        Screen.Guidance => "guidance",
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown screen."),
    };
}
