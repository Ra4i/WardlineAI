namespace WardlineAI.Maui.Services;

public static class ScreenLabels
{
    public const string Dashboard = "Начало";
    public const string Chat = "Чат";
    public const string Diary = "Дневник";
    public const string Progress = "Статистика";
    public const string Education = "Обучение";
    public const string Gamification = "Постижения";
    public const string Guidance = "Насоки";

    public const string Sos = "SOS";

    public const string SafeModeActive = "Безопасен режим е включен";

    public const string Growth = "Напредък";

    public static string For(Screen screen) => screen switch
    {
        Screen.Dashboard => Dashboard,
        Screen.Chat => Chat,
        Screen.Diary => Diary,
        Screen.Progress => Progress,
        Screen.Education => Education,
        Screen.Gamification => Gamification,
        Screen.Guidance => Guidance,
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown screen."),
    };
}
