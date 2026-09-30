namespace WardlineAI.Maui.Services;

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
